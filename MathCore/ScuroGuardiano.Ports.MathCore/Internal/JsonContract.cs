// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ScuroGuardiano.Ports.MathCore.Exceptions;
using ScuroGuardiano.Ports.MathCore.Internal.Json;

namespace ScuroGuardiano.Ports.MathCore.Internal;

/// <summary>
/// JSON contract with the Rust shim, shared by both engines. Serialization itself is generated
/// by <see cref="MathCoreJsonContext"/>; this only maps between the public types and the DTOs.
/// </summary>
/// <remarks>
/// The Wasm engine reads payloads as UTF-8 bytes from module memory; the native engine gets
/// strings from the P/Invoke marshaller. Hence a span and a string overload of each parser.
/// </remarks>
internal static class JsonContract
{
    private static MathCoreJsonContext Context => MathCoreJsonContext.Default;

    public static byte[] SerializeConfig(MathCoreOptions options) =>
        JsonSerializer.SerializeToUtf8Bytes(ConfigDto.From(options), Context.ConfigDto);

    public static byte[] SerializeSnippets(IEnumerable<LatexSnippet> snippets, out int count)
    {
        var dtos = snippets
            .Select(s =>
            {
                ArgumentNullException.ThrowIfNull(s.Latex, nameof(snippets));
                if (!Enum.IsDefined(s.Display))
                {
                    throw new ArgumentOutOfRangeException(nameof(snippets), s.Display, "Unknown MathDisplay value.");
                }

                return new SnippetDto(s.Latex, s.Display == MathDisplay.Block);
            })
            .ToArray();
        count = dtos.Length;
        return JsonSerializer.SerializeToUtf8Bytes(dtos, Context.SnippetDtoArray);
    }

    public static LatexError ParseLatexError(ReadOnlySpan<byte> json) => Deserialize(json, Context.LatexError);

    public static LatexError ParseLatexError(string json) => Deserialize(json, Context.LatexError);

    public static MacroDefinitionException ParseMacroError(ReadOnlySpan<byte> json) =>
        Deserialize(json, Context.MacroErrorDto).ToException();

    public static MacroDefinitionException ParseMacroError(string json) =>
        Deserialize(json, Context.MacroErrorDto).ToException();

    public static ConversionOutcome[] ParseOutcomes(ReadOnlySpan<byte> json, int expectedCount) =>
        ToOutcomes(Deserialize(json, Context.SnippetResultDtoArray), expectedCount);

    public static ConversionOutcome[] ParseOutcomes(string json, int expectedCount) =>
        ToOutcomes(Deserialize(json, Context.SnippetResultDtoArray), expectedCount);

    private static T Deserialize<T>(ReadOnlySpan<byte> json, JsonTypeInfo<T> typeInfo) where T : class =>
        JsonSerializer.Deserialize(json, typeInfo) ?? throw NullPayload();

    private static T Deserialize<T>(string json, JsonTypeInfo<T> typeInfo) where T : class =>
        JsonSerializer.Deserialize(json, typeInfo) ?? throw NullPayload();

    private static ConversionOutcome[] ToOutcomes(SnippetResultDto[] results, int expectedCount) =>
        results.Length == expectedCount
            ? results.Select(r => r.ToOutcome()).ToArray()
            : throw new InvalidOperationException($"math-core returned {results.Length} results for {expectedCount} snippets.");

    private static InvalidOperationException NullPayload() => new("math-core returned a null JSON payload.");
}
