// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Diagnostics.CodeAnalysis;
using ScuroGuardiano.Ports.MathCore.Exceptions;
using ScuroGuardiano.Ports.MathCore.Internal;
using ScuroGuardiano.Ports.MathCore.Wasm.Interop;

namespace ScuroGuardiano.Ports.MathCore.Wasm;

/// <summary>
/// Converts LaTeX math to MathML Core using the Rust <c>math-core</c> crate, which runs inside an
/// isolated WebAssembly (WASI) sandbox hosted by Wasmtime.
/// </summary>
/// <remarks>
/// <para>
/// Each instance owns its own sandbox (linear memory, limits, global state). Instances are
/// thread-safe, but calls on one instance are serialized; create several instances (or use
/// <see cref="Latex"/>, which pools them) to convert in parallel.
/// </para>
/// <para>
/// The first instance in a process compiles the embedded module, which takes a moment; later
/// instances are cheap to create.
/// </para>
/// </remarks>
public sealed class LatexToMathML : ILatexToMathML
{
    private readonly Lock _lock = new();
    private readonly byte[] _configJson;
    private readonly bool _usesTicker;
    private WasmSandbox? _sandbox;
    private int _handle;
    private bool _disposed;

    /// <summary>Creates a converter.</summary>
    /// <param name="options">Configuration; <see langword="null"/> for <see cref="MathCoreOptions.Default"/>.</param>
    /// <param name="limits">Sandbox limits; <see langword="null"/> for <see cref="SandboxLimits.Default"/>.</param>
    /// <exception cref="MacroDefinitionException">A macro in <see cref="MathCoreOptions.Macros"/> is invalid.</exception>
    /// <exception cref="MathCoreEngineException">
    /// The Wasmtime runtime could not be loaded (<see cref="EngineFailure.Unavailable"/>) or the sandbox
    /// failed to initialize under <paramref name="limits"/>.
    /// </exception>
    public LatexToMathML(MathCoreOptions? options = null, SandboxLimits? limits = null)
    {
        Options = options ?? MathCoreOptions.Default;
        Limits = limits ?? SandboxLimits.Default;
        Options.Validate();
        Limits.Validate();
        _configJson = JsonContract.SerializeConfig(Options);

        if (Limits.Timeout is not null)
        {
            WasmRuntime.AcquireTicker();
            _usesTicker = true;
        }

        try
        {
            // Create the sandbox eagerly, so invalid macros fail here and not on first use.
            lock (_lock)
            {
                EnsureSandbox();
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public MathCoreOptions Options { get; }

    /// <summary>The resource limits of this converter's sandbox.</summary>
    public SandboxLimits Limits { get; }

    /// <summary>Current size of the sandbox's WebAssembly linear memory in bytes, or 0 if not instantiated.</summary>
    internal long MemoryByteLength
    {
        get
        {
            lock (_lock)
            {
                return _sandbox?.MemoryByteLength ?? 0;
            }
        }
    }

    /// <inheritdoc/>
    /// <exception cref="MathCoreEngineException">The sandbox hit a limit or trapped.</exception>
    public ConversionResult Convert(string latex, MathDisplay display = MathDisplay.Inline) =>
        ConversionHelpers.Unwrap(ConvertCore(latex, display, globalState: false), latex);

    /// <inheritdoc/>
    /// <exception cref="MathCoreEngineException">The sandbox hit a limit or trapped.</exception>
    public ConversionResult ConvertWithGlobalState(string latex, MathDisplay display = MathDisplay.Inline) =>
        ConversionHelpers.Unwrap(ConvertCore(latex, display, globalState: true), latex);

    /// <inheritdoc/>
    public bool TryConvert(
        string latex,
        MathDisplay display,
        [NotNullWhen(true)] out ConversionResult? result,
        [NotNullWhen(false)] out LatexError? latexError) =>
        ConversionHelpers.Split(ConvertCore(latex, display, globalState: false), out result, out latexError);

    /// <inheritdoc/>
    public IReadOnlyList<ConversionOutcome> ConvertAll(IEnumerable<LatexSnippet> snippets)
    {
        ArgumentNullException.ThrowIfNull(snippets);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        var json = JsonContract.SerializeSnippets(snippets, out var count);
        if (count == 0)
        {
            return [];
        }

        var payload = Run(sandbox =>
        {
            var status = sandbox.ConvertAll(_handle, json);
            return Expect(sandbox, status, NativeStatus.Ok).ReadPayloadBytes();
        });
        return JsonContract.ParseOutcomes(payload, count);
    }

    /// <inheritdoc/>
    public void ResetGlobalState() =>
        Run(sandbox => Expect(sandbox, sandbox.ResetGlobalState(_handle), NativeStatus.Ok));

    /// <summary>
    /// Releases the sandbox of a converter that was not disposed. Needed for more than tidiness:
    /// Wasmtime keeps the WASI stderr callback (and through it the sandbox and its store) alive
    /// with a GC handle until the store is deleted, so the store's own finalizer never runs. This
    /// object is not reachable from there, so its finalizer does run, and also releases the ticker.
    /// </summary>
    ~LatexToMathML() => Release();

    /// <summary>Releases the sandbox.</summary>
    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }

    private void Release()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            Volatile.Write(ref _disposed, true);
            _sandbox?.Dispose();
            _sandbox = null;
            if (_usesTicker)
            {
                WasmRuntime.ReleaseTicker();
            }
        }
    }

    /// <summary>Calls a test hook export of the shim (e.g. <c>__mc_test_panic</c>).</summary>
    internal void InvokeTestHook(string export) => Run(sandbox =>
    {
        sandbox.InvokeExport(export);
        return 0;
    });

    private ConversionOutcome ConvertCore(string latex, MathDisplay display, bool globalState)
    {
        ArgumentNullException.ThrowIfNull(latex);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        var flags = ConversionHelpers.Flags(display, globalState);
        return Run<ConversionOutcome>(sandbox => sandbox.Convert(_handle, latex, flags) switch
        {
            NativeStatus.Ok => new ConversionOutcome.Success(new ConversionResult(sandbox.ReadPayloadString(), (ConversionWarnings)sandbox.LastAux)),
            NativeStatus.LatexError => new ConversionOutcome.Failure(JsonContract.ParseLatexError(sandbox.ReadPayloadBytes())),
            var other => throw Unexpected(sandbox, other),
        });
    }

    private T Run<T>(Func<WasmSandbox, T> action)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var sandbox = EnsureSandbox();
            try
            {
                return action(sandbox);
            }
            finally
            {
                if (sandbox.IsPoisoned)
                {
                    // The module aborted mid-call; throw it away. The next call builds a new one.
                    sandbox.Dispose();
                    _sandbox = null;
                }
            }
        }
    }

    private WasmSandbox EnsureSandbox()
    {
        if (_sandbox is not null)
        {
            return _sandbox;
        }

        var sandbox = new WasmSandbox(Limits);
        try
        {
            var status = sandbox.CreateConverter(_configJson, out var handle);
            if (status == NativeStatus.MacroError)
            {
                throw JsonContract.ParseMacroError(sandbox.ReadPayloadBytes());
            }

            Expect(sandbox, status, NativeStatus.Ok);
            _handle = handle;
            return _sandbox = sandbox;
        }
        catch
        {
            sandbox.Dispose();
            throw;
        }
    }

    private static WasmSandbox Expect(WasmSandbox sandbox, NativeStatus actual, NativeStatus expected) =>
        actual == expected ? sandbox : throw Unexpected(sandbox, actual);

    private static MathCoreException Unexpected(WasmSandbox sandbox, NativeStatus status) =>
        new($"math-core shim returned {status}: {sandbox.ReadPayloadString()}");
}
