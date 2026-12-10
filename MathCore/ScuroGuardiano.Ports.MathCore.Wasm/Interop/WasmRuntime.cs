// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Runtime.InteropServices;
using ScuroGuardiano.Ports.MathCore.Exceptions;
using Wasmtime;

namespace ScuroGuardiano.Ports.MathCore.Wasm.Interop;

/// <summary>
/// Process-wide Wasmtime state: one <see cref="Engine"/>, the compiled module (compiling it is
/// the expensive part, so it happens once) and the epoch ticker that drives timeouts.
/// </summary>
internal static class WasmRuntime
{
    internal const string ResourceName = "ScuroGuardiano.Ports.MathCore.Wasm.math_core_wasi.wasm";

    /// <summary>Must match <c>ABI_VERSION</c> in <c>rust/wasi/src/lib.rs</c>.</summary>
    internal const int AbiVersion = 2;

    /// <summary>How often the engine's epoch is incremented while a timeout is in use.</summary>
    internal static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(10);

    private static readonly Lazy<(Engine Engine, Module Module)> LazyRuntime =
        new(Create, LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly EpochTicker Ticker = new(() =>
    {
        var engine = Engine;
        return new Timer(static e => ((Engine)e!).IncrementEpoch(), engine, TickInterval, TickInterval);
    });

    /// <summary>
    /// Whether Wasmtime may detect traps through hardware exceptions (guard pages for out-of-bounds
    /// access and stack overflow, <c>ud2</c> for <c>unreachable</c>). On Windows, inside a .NET
    /// process, such a trap terminated the process (0xC0000409; seen on win-x64 CI, independent of
    /// CET), while traps Wasmtime raises itself (e.g. the epoch timeout) worked. So on Windows it
    /// emits explicit checks instead: every trap is then raised in software, at a cost of roughly
    /// 5–15% conversion time and a slower module compilation.
    /// </summary>
    internal static bool UseSignalsBasedTraps { get; } = !OperatingSystem.IsWindows();

    internal static Engine Engine => LazyRuntime.Value.Engine;

    internal static Module Module => LazyRuntime.Value.Module;

    /// <summary>Number of converters that currently hold the epoch ticker.</summary>
    internal static int TickerUsers => Ticker.Users;

    private static (Engine, Module) Create()
    {
        Engine? engine = null;
        try
        {
            // Epoch interruption is cheap (a load + compare at loop headers and function entries) and
            // makes timeouts possible without fuel metering.
            var config = new Config()
                .WithEpochInterruption(true)
                .WithOptimizationLevel(OptimizationLevel.Speed)
                .WithSignalsBasedTraps(UseSignalsBasedTraps);
            engine = new Engine(config);
            using var wasm = typeof(WasmRuntime).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' is missing.");
            var module = Module.FromStream(engine, "math_core_wasi", wasm);
            return (engine, module);
        }
        catch (Exception ex)
        {
            engine?.Dispose();
            if (IsNativeLoadFailure(ex))
            {
                throw CreateUnavailableException(ex);
            }

            throw;
        }
    }

    internal static bool IsNativeLoadFailure(Exception ex) => ex switch
    {
        DllNotFoundException or EntryPointNotFoundException or BadImageFormatException => true,
        TypeInitializationException { InnerException: { } inner } => IsNativeLoadFailure(inner),
        _ => false,
    };

    internal static MathCoreEngineException CreateUnavailableException(Exception ex)
    {
        var message = $"The Wasmtime native runtime could not be loaded on {RuntimeInformation.RuntimeIdentifier} ({ex.Message}).";
        return new MathCoreEngineException(
            EngineFailure.Unavailable,
            message,
            innerException: new PlatformNotSupportedException(message, ex));
    }

    /// <summary>Number of epoch ticks that cover <paramref name="timeout"/> (+1 for the partial tick in progress).</summary>
    internal static ulong TicksFor(TimeSpan timeout) => (ulong)Math.Ceiling(timeout / TickInterval) + 1;

    /// <summary>Starts the epoch ticker if this is its first user.</summary>
    internal static void AcquireTicker() => Ticker.Acquire();

    /// <summary>Stops the epoch ticker when its last user goes away.</summary>
    internal static void ReleaseTicker() => Ticker.Release();

    /// <summary>
    /// Reference-counted lifecycle for the background epoch timer: starts on the 0 -> 1 transition
    /// before incrementing the count so initialization failures never poison future acquisitions.
    /// </summary>
    internal sealed class EpochTicker(Func<IDisposable> start)
    {
        private readonly Lock _lock = new();
        private IDisposable? _timer;
        private int _users;

        internal int Users
        {
            get
            {
                lock (_lock)
                {
                    return _users;
                }
            }
        }

        internal bool IsRunning
        {
            get
            {
                lock (_lock)
                {
                    return _timer is not null;
                }
            }
        }

        internal void Acquire()
        {
            lock (_lock)
            {
                if (_users == 0)
                {
                    _timer = start();
                }

                _users++;
            }
        }

        internal void Release()
        {
            lock (_lock)
            {
                if (_users == 0)
                {
                    return;
                }

                if (--_users == 0)
                {
                    _timer?.Dispose();
                    _timer = null;
                }
            }
        }
    }
}
