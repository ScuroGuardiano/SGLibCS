using System.Diagnostics.CodeAnalysis;
using ScuroGuardiano.Ports.MathCore.Interop;

namespace ScuroGuardiano.Ports.MathCore;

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
public sealed class LatexToMathML : IDisposable
{
    private const int FlagBlock = 1;
    private const int FlagGlobalState = 2;

    private readonly Lock _lock = new();
    private readonly byte[] _configJson;
    private readonly bool _usesTicker;
    private WasmSandbox? _sandbox;
    private int _handle;
    private bool _disposed;

    /// <summary>Creates a converter.</summary>
    /// <param name="options">Configuration; <see langword="null"/> for <see cref="MathCoreOptions.Default"/>.</param>
    /// <exception cref="MacroDefinitionException">A macro in <see cref="MathCoreOptions.Macros"/> is invalid.</exception>
    public LatexToMathML(MathCoreOptions? options = null)
    {
        Options = options ?? MathCoreOptions.Default;
        Options.Validate();
        _configJson = NativeJson.SerializeConfig(Options);

        if (Options.Limits.Timeout is not null)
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

    /// <summary>The configuration of this converter.</summary>
    public MathCoreOptions Options { get; }

    /// <summary>
    /// Converts one snippet. Each call starts from a clean state: equation numbers start at 1 and
    /// <c>\newcommand</c>s from earlier calls are not visible.
    /// </summary>
    /// <exception cref="LatexConversionException">The input is not valid LaTeX.</exception>
    /// <exception cref="MathCoreSandboxException">The sandbox hit a limit or trapped.</exception>
    public ConversionResult Convert(string latex, MathDisplay display = MathDisplay.Inline) =>
        Unwrap(ConvertCore(latex, display, globalState: false), latex);

    /// <summary>
    /// Converts one snippet, sharing state with earlier calls of this method: equations are
    /// numbered continuously and <c>\label</c>s accumulate (and, with
    /// <see cref="MathCoreOptions.GlobalGroup"/>, <c>\newcommand</c>s persist).
    /// Reset with <see cref="ResetGlobalState"/>.
    /// </summary>
    /// <inheritdoc cref="Convert" path="/exception"/>
    public ConversionResult ConvertWithGlobalState(string latex, MathDisplay display = MathDisplay.Inline) =>
        Unwrap(ConvertCore(latex, display, globalState: true), latex);

    /// <summary>Like <see cref="Convert"/>, but reports invalid LaTeX through <paramref name="error"/> instead of throwing.</summary>
    /// <exception cref="MathCoreSandboxException">The sandbox hit a limit or trapped.</exception>
    public bool TryConvert(
        string latex,
        MathDisplay display,
        [NotNullWhen(true)] out ConversionResult? result,
        [NotNullWhen(false)] out LatexError? error)
    {
        (result, error) = ConvertCore(latex, display, globalState: false) switch
        {
            ConversionResult ok => (ok, (LatexError?)null),
            LatexError err => ((ConversionResult?)null, err),
            null => throw new System.Diagnostics.UnreachableException("Empty conversion outcome."),
        };
        return result is not null;
    }

    /// <summary>
    /// Converts a whole document's snippets at once. Unlike repeated calls, this resolves forward
    /// references: an <c>\eqref</c> may point at a <c>\label</c> in a later snippet. Equations are
    /// numbered across the snippets, starting at 1; the global state is not used.
    /// </summary>
    /// <returns>One outcome per snippet, in order; invalid snippets yield a <see cref="LatexError"/>.</returns>
    /// <exception cref="MathCoreSandboxException">The sandbox hit a limit or trapped.</exception>
    public IReadOnlyList<ConversionOutcome> ConvertAll(IEnumerable<LatexSnippet> snippets)
    {
        ArgumentNullException.ThrowIfNull(snippets);
        var json = NativeJson.SerializeSnippets(snippets, out var count);
        if (count == 0)
        {
            return [];
        }

        var payload = Run(sandbox =>
        {
            var status = sandbox.ConvertAll(_handle, json.WrittenSpan);
            return Expect(sandbox, status, NativeStatus.Ok).ReadPayloadBytes();
        });
        return NativeJson.ParseOutcomes(payload, count);
    }

    /// <summary>Resets the equation counter, the labels and the global <c>\newcommand</c>s.</summary>
    public void ResetGlobalState() =>
        Run(sandbox => Expect(sandbox, sandbox.ResetGlobalState(_handle), NativeStatus.Ok));

    /// <summary>Releases the sandbox.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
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
        var flags = (display == MathDisplay.Block ? FlagBlock : 0) | (globalState ? FlagGlobalState : 0);
        return Run<ConversionOutcome>(sandbox => sandbox.Convert(_handle, latex, flags) switch
        {
            NativeStatus.Ok => new ConversionResult(sandbox.ReadPayloadString(), (ConversionWarnings)sandbox.LastAux),
            NativeStatus.LatexError => NativeJson.ParseLatexError(sandbox.ReadPayloadBytes()),
            var other => throw Unexpected(sandbox, other),
        });
    }

    private static ConversionResult Unwrap(ConversionOutcome outcome, string latex) => outcome switch
    {
        ConversionResult ok => ok,
        LatexError err => throw new LatexConversionException(err, latex),
    };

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

        var sandbox = new WasmSandbox(Options.Limits);
        try
        {
            var status = sandbox.CreateConverter(_configJson, out var handle);
            if (status == NativeStatus.MacroError)
            {
                throw NativeJson.ParseMacroError(sandbox.ReadPayloadBytes());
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
