// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Text;
using ScuroGuardiano.Ports.MathCore.Exceptions;
using Wasmtime;
using ScuroGuardiano.Ports.MathCore.Internal;

namespace ScuroGuardiano.Ports.MathCore.Wasm.Interop;

/// <summary>
/// One isolated instance of the math-core module: its own <see cref="Store"/>, linear memory and
/// limits. Not thread-safe; callers serialize access. After any trap the instance is considered
/// <see cref="IsPoisoned">poisoned</see> (Rust aborted without unwinding) and must be discarded.
/// </summary>
internal sealed class WasmSandbox : IDisposable
{
    /// <summary>Deadline used without a timeout; far enough to never fire, small enough to never overflow.</summary>
    private const ulong NoDeadline = 1UL << 48;

    private const int MaxDiagnosticsBytes = 8 * 1024;

    private readonly Store _store;
    private readonly Memory _memory;
    private readonly ulong _deadlineTicks;
    private readonly uint _outPtr;
    private readonly MemoryStream _stderr = new();

    private readonly Func<int, int> _alloc;
    private readonly Action<int, int> _free;
    private readonly Action _clearOut;
    private readonly Func<int, int, int> _converterNew;
    private readonly Func<int, int> _converterFree;
    private readonly Func<int, int, int, int, int> _convert;
    private readonly Func<int, int, int, int> _convertAll;
    private readonly Func<int, int> _resetGlobalState;
    private readonly Instance _instance;

    public WasmSandbox(SandboxLimits limits)
    {
        var engine = WasmRuntime.Engine;
        var module = WasmRuntime.Module;
        _deadlineTicks = limits.Timeout is { } t ? WasmRuntime.TicksFor(t) : NoDeadline;
        _store = new Store(engine);
        try
        {
            if (limits.MaxMemoryBytes is { } maxMemory)
            {
                _store.SetLimits(memorySize: maxMemory, tableElements: null, instances: 1, tables: null, memories: 1);
            }

            // Deliberately minimal WASI: no arguments, no environment, no preopened directories,
            // no stdin/stdout. Only stderr is captured, to surface Rust panic messages.
            _store.SetWasiConfiguration(new WasiConfiguration().WithStandardErrorCallback(OnStderr));
            _store.SetEpochDeadline(NoDeadline);

            using var linker = new Linker(engine);
            linker.DefineWasi();
            _instance = Wrap(() => linker.Instantiate(_store, module));

            _memory = _instance.GetMemory("memory") ?? throw MissingExport("memory");
            _alloc = Require(_instance.GetFunction<int, int>("mc_alloc"), "mc_alloc");
            _free = Require(_instance.GetAction<int, int>("mc_free"), "mc_free");
            _clearOut = Require(_instance.GetAction("mc_clear_out"), "mc_clear_out");
            _converterNew = Require(_instance.GetFunction<int, int, int>("mc_converter_new"), "mc_converter_new");
            _converterFree = Require(_instance.GetFunction<int, int>("mc_converter_free"), "mc_converter_free");
            _convert = Require(_instance.GetFunction<int, int, int, int, int>("mc_convert"), "mc_convert");
            _convertAll = Require(_instance.GetFunction<int, int, int, int>("mc_convert_all"), "mc_convert_all");
            _resetGlobalState = Require(_instance.GetFunction<int, int>("mc_reset_global_state"), "mc_reset_global_state");

            // A WASI reactor may need initialization before any other export is called.
            if (_instance.GetAction("_initialize") is { } initialize)
            {
                Wrap(initialize);
            }

            var abiVersion = Wrap(Require(_instance.GetFunction<int>("mc_abi_version"), "mc_abi_version"));
            if (abiVersion != WasmRuntime.AbiVersion)
            {
                throw new InvalidOperationException(
                    $"Embedded math-core module has ABI version {abiVersion}, expected {WasmRuntime.AbiVersion}.");
            }

            _outPtr = unchecked((uint)Wrap(Require(_instance.GetFunction<int>("mc_out"), "mc_out")));
        }
        catch
        {
            _store.Dispose();
            throw;
        }
    }

    /// <summary>A call trapped; the instance's internal state can no longer be trusted.</summary>
    public bool IsPoisoned { get; private set; }

    /// <summary>Current size of the sandbox's WebAssembly linear memory in bytes.</summary>
    public long MemoryByteLength => _memory.GetLength();

    /// <summary>Auxiliary integer of the last call (handle or warning bits).</summary>
    public int LastAux => _memory.ReadInt32(_outPtr + 8L);

    public NativeStatus CreateConverter(ReadOnlySpan<byte> configJson, out int handle)
    {
        var status = CallWithInput(configJson, static (s, ptr, len, _, _) => s._converterNew(ptr, len), 0, 0);
        handle = status == NativeStatus.Ok ? LastAux : -1;
        return status;
    }

    public NativeStatus FreeConverter(int handle) => (NativeStatus)Wrap(() => _converterFree(handle));

    public NativeStatus Convert(int handle, string latex, int flags)
    {
        // Encode straight into the module's memory: no intermediate byte[].
        var byteCount = Encoding.UTF8.GetByteCount(latex);
        var ptr = Allocate(byteCount);
        try
        {
            if (byteCount > 0)
            {
                Encoding.UTF8.GetBytes(latex, _memory.GetSpan((uint)ptr, byteCount));
            }

            return (NativeStatus)Wrap(() => _convert(handle, ptr, byteCount, flags));
        }
        finally
        {
            FreeIfAlive(ptr, byteCount);
        }
    }

    public NativeStatus ConvertAll(int handle, ReadOnlySpan<byte> snippetsJson) =>
        CallWithInput(snippetsJson, static (s, ptr, len, h, _) => s._convertAll(h, ptr, len), handle, 0);

    public NativeStatus ResetGlobalState(int handle) => (NativeStatus)Wrap(() => _resetGlobalState(handle));

    /// <summary>Copies the last call's payload out of the module as a string and releases the module's buffer.</summary>
    public string ReadPayloadString()
    {
        var (ptr, len) = PayloadLocation();
        if (len == 0)
        {
            return "";
        }

        try
        {
            return Encoding.UTF8.GetString(_memory.GetSpan(ptr, len));
        }
        finally
        {
            ClearOutIfAlive();
        }
    }

    /// <summary>Copies the last call's payload out of the module and releases the module's buffer.</summary>
    public byte[] ReadPayloadBytes()
    {
        var (ptr, len) = PayloadLocation();
        if (len == 0)
        {
            return [];
        }

        try
        {
            return _memory.GetSpan(ptr, len).ToArray();
        }
        finally
        {
            ClearOutIfAlive();
        }
    }

    /// <summary>Calls an export by name; used only by tests to reach the shim's test hooks.</summary>
    internal void InvokeExport(string name)
    {
        var action = _instance.GetAction(name) ?? throw MissingExport(name);
        Wrap(action);
    }

    public void Dispose()
    {
        _store.Dispose();
        _stderr.Dispose();
    }

    internal static int ValidatePayloadBounds(uint ptr, uint len, long memoryByteLength)
    {
        if (len == 0)
        {
            return 0;
        }

        if (memoryByteLength < 0 || (ulong)ptr + len > (ulong)memoryByteLength)
        {
            throw new MathCoreEngineException(
                EngineFailure.Trap,
                $"The sandbox returned an out-of-bounds payload descriptor (ptr={ptr}, len={len}, memory={memoryByteLength}).");
        }

        if (len > int.MaxValue)
        {
            throw new MathCoreEngineException(
                EngineFailure.OutOfMemory,
                $"The sandbox returned a payload of {len:N0} bytes, which exceeds the maximum supported host buffer size ({int.MaxValue:N0} bytes).");
        }

        return (int)len;
    }

    private (uint Ptr, int Len) PayloadLocation()
    {
        var ptr = unchecked((uint)_memory.ReadInt32(_outPtr));
        var len = unchecked((uint)_memory.ReadInt32(_outPtr + 4L));
        try
        {
            var validatedLen = ValidatePayloadBounds(ptr, len, _memory.GetLength());
            return (ptr, validatedLen);
        }
        catch (MathCoreEngineException ex)
        {
            if (ex.Reason == EngineFailure.Trap)
            {
                IsPoisoned = true;
            }
            else
            {
                ClearOutIfAlive();
            }

            throw;
        }
    }

    private NativeStatus CallWithInput(
        ReadOnlySpan<byte> input, Func<WasmSandbox, int, int, int, int, int> call, int a, int b)
    {
        var len = input.Length;
        var ptr = Allocate(len);
        try
        {
            if (len > 0)
            {
                input.CopyTo(_memory.GetSpan((uint)ptr, len));
            }

            return (NativeStatus)Wrap(() => call(this, ptr, len, a, b));
        }
        finally
        {
            FreeIfAlive(ptr, len);
        }
    }

    private void FreeIfAlive(int ptr, int len)
    {
        if (len > 0 && ptr != 0 && !IsPoisoned)
        {
            Wrap(() => _free(ptr, len));
        }
    }

    private void ClearOutIfAlive()
    {
        if (!IsPoisoned)
        {
            Wrap(_clearOut);
        }
    }

    private int Allocate(int length)
    {
        if (length == 0)
        {
            return 0;
        }

        var ptr = Wrap(() => _alloc(length));
        if (ptr == 0)
        {
            throw new MathCoreEngineException(
                EngineFailure.OutOfMemory,
                $"The sandbox could not allocate {length:N0} bytes for the input (memory limit reached).");
        }

        return ptr;
    }

    private void Wrap(Action call) => Wrap(() =>
    {
        call();
        return 0;
    });

    /// <summary>Runs a call into the module, translating traps into <see cref="MathCoreEngineException"/>.</summary>
    private T Wrap<T>(Func<T> call)
    {
        ObjectDisposedException.ThrowIf(IsPoisoned, this);
        _stderr.SetLength(0);
        _store.SetEpochDeadline(_deadlineTicks);
        try
        {
            return call();
        }
        catch (TrapException ex)
        {
            IsPoisoned = true;
            throw Translate(ex);
        }
        catch (WasmtimeException ex)
        {
            IsPoisoned = true;
            var diagnostics = Diagnostics();
            throw new MathCoreEngineException(
                EngineFailure.Trap, $"The WebAssembly runtime failed: {ex.Message}", diagnostics, ex);
        }
        finally
        {
            if (!IsPoisoned)
            {
                _store.SetEpochDeadline(NoDeadline);
            }
        }
    }

    private MathCoreEngineException Translate(TrapException ex)
    {
        var diagnostics = Diagnostics();
        return ex.Type switch
        {
            TrapCode.Interrupt => new(EngineFailure.Timeout, "The conversion exceeded the sandbox timeout.", diagnostics, ex),
            TrapCode.StackOverflow => new(EngineFailure.StackOverflow, "The conversion overflowed the sandbox stack (input nested too deeply?).", diagnostics, ex),
            _ when diagnostics?.Contains("memory allocation of", StringComparison.Ordinal) == true =>
                new(EngineFailure.OutOfMemory, "The conversion exceeded the sandbox memory limit.", diagnostics, ex),
            _ when diagnostics?.Contains("panicked", StringComparison.Ordinal) == true =>
                new(EngineFailure.Panic, $"math-core panicked: {FirstPanicLine(diagnostics)}", diagnostics, ex),
            _ => new(EngineFailure.Trap, $"The WebAssembly module trapped ({ex.Type}).", diagnostics, ex),
        };
    }

    private static string FirstPanicLine(string diagnostics)
    {
        // Rust's default hook prints "thread '<name>' panicked at <file>:<line>:<col>:\n<message>".
        var lines = diagnostics.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var at = Array.FindIndex(lines, l => l.Contains("panicked", StringComparison.Ordinal));
        return at >= 0 && at + 1 < lines.Length ? lines[at + 1] : lines.FirstOrDefault() ?? "";
    }

    private string? Diagnostics() =>
        _stderr.Length == 0 ? null : Encoding.UTF8.GetString(_stderr.GetBuffer(), 0, (int)_stderr.Length).Trim();

    private void OnStderr(ReadOnlySpan<byte> data)
    {
        var room = MaxDiagnosticsBytes - (int)_stderr.Length;
        if (room > 0)
        {
            _stderr.Write(data[..Math.Min(room, data.Length)]);
        }
    }

    private static T Require<T>(T? export, string name)
        where T : class => export ?? throw MissingExport(name);

    private static InvalidOperationException MissingExport(string name) =>
        new($"The embedded math-core module does not export '{name}' with the expected signature.");
}
