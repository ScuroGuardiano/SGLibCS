// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Internal.Json;

/// <summary>
/// One result of <c>convert_all</c> (<c>SnippetResultJson</c> in Rust, an untagged enum):
/// either <c>{"mathml", "warnings"}</c> or <c>{"error"}</c>.
/// </summary>
internal sealed record SnippetResultDto(string? Mathml = null, ConversionWarnings Warnings = default, LatexError? Error = null)
{
    public ConversionOutcome ToOutcome() => (Mathml, Error) switch
    {
        ({ } mathml, null) => new ConversionOutcome.Success(new ConversionResult(mathml, Warnings)),
        (null, { } error) => new ConversionOutcome.Failure(error),
        _ => throw new InvalidOperationException("math-core returned a result with both or neither of 'mathml' and 'error'."),
    };
}
