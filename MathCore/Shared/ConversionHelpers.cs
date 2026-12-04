
namespace ScuroGuardiano.Ports.MathCore.Internal;

/// <summary>Status codes of both FFI layers (<c>Status</c> in <c>rust/shim/src/lib.rs</c>).</summary>
internal enum NativeStatus
{
    Ok = 0,
    LatexError = 1,
    MacroError = 2,
    InvalidArgument = 3,
    InvalidHandle = 4,
    Panic = 5,
}

/// <summary>Engine-independent glue shared by the Native and Wasm converters (compiled into both).</summary>
internal static class ConversionHelpers
{
    private const int FlagBlock = 1;
    private const int FlagGlobalState = 2;

    /// <summary>The <c>flags</c> argument of a conversion call.</summary>
    public static int Flags(MathDisplay display, bool globalState) =>
        (display == MathDisplay.Block ? FlagBlock : 0) | (globalState ? FlagGlobalState : 0);

    /// <summary>Returns the result or throws <see cref="LatexConversionException"/>.</summary>
    public static ConversionResult Unwrap(ConversionOutcome outcome, string latex) => outcome switch
    {
        ConversionOutcome.Success(var result) => result,
        ConversionOutcome.Failure(var error) => throw new LatexConversionException(error, latex),
    };

    /// <summary>Splits an outcome into the out parameters of <c>TryConvert</c>.</summary>
    public static bool Split(ConversionOutcome outcome, out ConversionResult? result, out LatexError? error)
    {
        (result, error) = outcome switch
        {
            ConversionOutcome.Success(var ok) => (ok, (LatexError?)null),
            ConversionOutcome.Failure(var err) => ((ConversionResult?)null, err),
        };
        return result is not null;
    }
}
