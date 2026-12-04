using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using ScuroGuardiano.Ports.MathCore.Internal;
using ScuroGuardiano.Ports.MathCore.Native.Interop;

namespace ScuroGuardiano.Ports.MathCore.Native;

/// <summary>
/// Converts LaTeX math to MathML Core using the Rust <c>math-core</c> crate, compiled as a native
/// library and called through P/Invoke.
/// </summary>
/// <remarks>
/// <para>
/// Instances are thread-safe. Calls that use fresh state (<see cref="Convert"/>,
/// <see cref="TryConvert"/>, <see cref="ConvertAll"/>) run in parallel on one instance;
/// calls that use the global state (<see cref="ConvertWithGlobalState"/>,
/// <see cref="ResetGlobalState"/>) are serialized.
/// </para>
/// <para>
/// Rust panics are caught at the library boundary and reported as
/// <see cref="MathCoreEngineException"/>. The native engine has no sandbox, timeout or memory
/// limit; for untrusted input prefer <c>ScuroGuardiano.Ports.MathCore.Wasm</c>, see the README.
/// </para>
/// </remarks>
public sealed class LatexToMathML : ILatexToMathML
{
    /// <summary>Inputs up to this many UTF-8 bytes are encoded on the stack.</summary>
    private const int StackallocThreshold = 1024;

    private readonly ConverterHandle _handle;

    /// <summary>Creates a converter.</summary>
    /// <param name="options">Configuration; <see langword="null"/> for <see cref="MathCoreOptions.Default"/>.</param>
    /// <param name="limits">Native engine limits; <see langword="null"/> for <see cref="NativeLimits.Default"/>.</param>
    /// <exception cref="MacroDefinitionException">A macro in <see cref="MathCoreOptions.Macros"/> is invalid.</exception>
    /// <exception cref="MathCoreEngineException">
    /// <see cref="EngineFailure.Unavailable"/>: there is no native library for this platform.
    /// </exception>
    public unsafe LatexToMathML(MathCoreOptions? options = null, NativeLimits? limits = null)
    {
        Options = options ?? MathCoreOptions.Default;
        Limits = limits ?? NativeLimits.Default;
        Options.Validate();
        Limits.Validate();
        NativeLibraryCheck.EnsureAvailable();

        var config = JsonContract.SerializeConfig(Options);
        NativeBuffer output = default;
        int status;
        fixed (byte* p = config)
        {
            status = NativeMethods.ConverterNew(p, (nuint)config.Length, (nuint)Limits.MaxStackBytes, out _handle, &output);
        }

        try
        {
            switch ((NativeStatus)status)
            {
                case NativeStatus.Ok:
                    return;
                case NativeStatus.MacroError:
                    throw JsonContract.ParseMacroError(output.Span.ToArray());
                default:
                    throw Failure((NativeStatus)status, output);
            }
        }
        catch
        {
            _handle.Dispose();
            throw;
        }
        finally
        {
            NativeMethods.BufferFree(&output);
        }
    }

    /// <inheritdoc/>
    public MathCoreOptions Options { get; }

    /// <summary>The native engine limits of this converter.</summary>
    public NativeLimits Limits { get; }

    /// <inheritdoc/>
    public ConversionResult Convert(string latex, MathDisplay display = MathDisplay.Inline) =>
        ConversionHelpers.Unwrap(ConvertCore(latex, display, globalState: false), latex);

    /// <inheritdoc/>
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
    public unsafe IReadOnlyList<ConversionOutcome> ConvertAll(IEnumerable<LatexSnippet> snippets)
    {
        ArgumentNullException.ThrowIfNull(snippets);
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        var json = JsonContract.SerializeSnippets(snippets, out var count);
        if (count == 0)
        {
            return [];
        }

        NativeBuffer output = default;
        try
        {
            int status;
            fixed (byte* p = json.WrittenSpan)
            {
                status = NativeMethods.ConvertAll(_handle, p, (nuint)json.WrittenCount, &output);
            }

            return (NativeStatus)status == NativeStatus.Ok
                ? JsonContract.ParseOutcomes(output.Span.ToArray(), count)
                : throw Failure((NativeStatus)status, output);
        }
        finally
        {
            NativeMethods.BufferFree(&output);
        }
    }

    /// <inheritdoc/>
    public unsafe void ResetGlobalState()
    {
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        NativeBuffer output = default;
        try
        {
            var status = (NativeStatus)NativeMethods.ResetGlobalState(_handle, &output);
            if (status != NativeStatus.Ok)
            {
                throw Failure(status, output);
            }
        }
        finally
        {
            NativeMethods.BufferFree(&output);
        }
    }

    /// <summary>Frees the native converter once no call is using it.</summary>
    public void Dispose() => _handle.Dispose();

    /// <summary>Makes the library panic while holding the shared or exclusive lock (test hook).</summary>
    internal unsafe void InvokeTestPanic(bool global)
    {
        NativeBuffer output = default;
        try
        {
            var status = (NativeStatus)NativeMethods.TestPanic(_handle, global ? 1u : 0u, &output);
            throw Failure(status, output);
        }
        finally
        {
            NativeMethods.BufferFree(&output);
        }
    }

    private unsafe ConversionOutcome ConvertCore(string latex, MathDisplay display, bool globalState)
    {
        ArgumentNullException.ThrowIfNull(latex);
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        var flags = (uint)ConversionHelpers.Flags(display, globalState);

        var byteCount = Encoding.UTF8.GetByteCount(latex);
        byte[]? rented = null;
        var utf8 = byteCount <= StackallocThreshold
            ? stackalloc byte[StackallocThreshold]
            : (rented = ArrayPool<byte>.Shared.Rent(byteCount));
        NativeBuffer output = default;
        try
        {
            var length = Encoding.UTF8.GetBytes(latex, utf8);
            uint warnings = 0;
            int status;
            fixed (byte* p = utf8)
            {
                status = NativeMethods.Convert(_handle, p, (nuint)length, flags, &output, &warnings);
            }

            return (NativeStatus)status switch
            {
                NativeStatus.Ok => new ConversionResult(Encoding.UTF8.GetString(output.Span), (ConversionWarnings)warnings),
                NativeStatus.LatexError => JsonContract.ParseLatexError(output.Span.ToArray()),
                var other => throw Failure(other, output),
            };
        }
        finally
        {
            NativeMethods.BufferFree(&output);
            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    private static MathCoreException Failure(NativeStatus status, NativeBuffer output)
    {
        var message = Encoding.UTF8.GetString(output.Span);
        return status == NativeStatus.Panic
            ? new MathCoreEngineException(EngineFailure.Panic, $"math-core panicked: {message}", message)
            : new MathCoreException($"math-core native library returned {status}: {message}");
    }
}
