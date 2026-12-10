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
    private readonly ConverterHandle _handle;

    /// <summary>Creates a converter.</summary>
    /// <param name="options">Configuration; <see langword="null"/> for <see cref="MathCoreOptions.Default"/>.</param>
    /// <param name="limits">Native engine limits; <see langword="null"/> for <see cref="NativeLimits.Default"/>.</param>
    /// <exception cref="MacroDefinitionException">A macro in <see cref="MathCoreOptions.Macros"/> is invalid.</exception>
    /// <exception cref="MathCoreEngineException">
    /// <see cref="EngineFailure.Unavailable"/>: there is no native library for this platform.
    /// </exception>
    public LatexToMathML(MathCoreOptions? options = null, NativeLimits? limits = null)
    {
        Options = options ?? MathCoreOptions.Default;
        Limits = limits ?? NativeLimits.Default;
        Options.Validate();
        Limits.Validate();
        NativeLibraryCheck.EnsureAvailable();

        var config = JsonContract.SerializeConfig(Options);
        var status = (NativeStatus)NativeMethods.ConverterNew(
            config, (nuint)config.Length, (nuint)Limits.MaxStackBytes, out _handle, out var message);
        if (status == NativeStatus.Ok)
        {
            return;
        }

        _handle.Dispose();
        throw status == NativeStatus.MacroError
            ? JsonContract.ParseMacroError(RequirePayload(status, message))
            : Failure(status, message);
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
    public IReadOnlyList<ConversionOutcome> ConvertAll(IEnumerable<LatexSnippet> snippets)
    {
        ArgumentNullException.ThrowIfNull(snippets);
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        var json = JsonContract.SerializeSnippets(snippets, out var count);
        if (count == 0)
        {
            return [];
        }

        var status = (NativeStatus)NativeMethods.ConvertAll(_handle, json, (nuint)json.Length, out var result);
        return status == NativeStatus.Ok
            ? JsonContract.ParseOutcomes(RequirePayload(status, result), count)
            : throw Failure(status, result);
    }

    /// <inheritdoc/>
    public void ResetGlobalState()
    {
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        var status = (NativeStatus)NativeMethods.ResetGlobalState(_handle, out var message);
        if (status != NativeStatus.Ok)
        {
            throw Failure(status, message);
        }
    }

    /// <summary>Frees the native converter once no call is using it.</summary>
    public void Dispose() => _handle.Dispose();

    /// <summary>Makes the library panic while holding the shared or exclusive lock (test hook).</summary>
    internal void InvokeTestPanic(bool global)
    {
        var status = (NativeStatus)NativeMethods.TestPanic(_handle, global ? 1u : 0u, out var message);
        throw Failure(status, message);
    }

    private ConversionOutcome ConvertCore(string latex, MathDisplay display, bool globalState)
    {
        ArgumentNullException.ThrowIfNull(latex);
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        var flags = (uint)ConversionHelpers.Flags(display, globalState);

        var status = (NativeStatus)NativeMethods.Convert(_handle, latex, (nuint)latex.Length, flags, out var result, out var warnings);
        return status switch
        {
            NativeStatus.Ok => new ConversionOutcome.Success(new ConversionResult(result ?? "", (ConversionWarnings)warnings)),
            NativeStatus.LatexError => new ConversionOutcome.Failure(JsonContract.ParseLatexError(RequirePayload(status, result))),
            _ => throw Failure(status, result),
        };
    }

    private static string RequirePayload(NativeStatus status, string? payload) =>
        payload ?? throw new MathCoreException($"math-core native library returned {status} with a null payload.");

    private static MathCoreException Failure(NativeStatus status, string? message) => status == NativeStatus.Panic
        ? new MathCoreEngineException(EngineFailure.Panic, $"math-core panicked: {message}", message)
        : new MathCoreException($"math-core native library returned {status}: {message}");
}
