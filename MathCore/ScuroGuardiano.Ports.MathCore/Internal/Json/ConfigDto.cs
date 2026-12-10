// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Text.Json.Serialization;

namespace ScuroGuardiano.Ports.MathCore.Internal.Json;

/// <summary>Converter configuration as the shim reads it (<c>ConfigDto</c> in Rust).</summary>
internal sealed record ConfigDto(
    [property: JsonConverter(typeof(CamelCaseEnumConverter<PrettyPrint>))] PrettyPrint PrettyPrint,
    bool XmlNamespace,
    bool IgnoreUnknownCommands,
    bool Annotation,
    bool AllowUnreliableRendering,
    bool GlobalGroup,
    [property: JsonConverter(typeof(CamelCaseEnumConverter<UnicodeSubstitution>))] UnicodeSubstitution UnicodeSubstitution,
    string? UnknownCommandCssClass,
    bool IndentWithTabs,
    int IndentSpaces,
    int? MaxExpansions,
    string IdPrefix,
    IReadOnlyList<LatexMacro> Macros)
{
    public static ConfigDto From(MathCoreOptions options) => new(
        options.PrettyPrint,
        options.XmlNamespace,
        options.IgnoreUnknownCommands,
        options.Annotation,
        options.AllowUnreliableRendering,
        options.GlobalGroup,
        options.UnicodeSubstitution,
        options.UnknownCommandCssClass,
        options.Indentation.UseTabs,
        options.Indentation.SpaceCount,
        options.MaxExpansions,
        options.IdPrefix,
        options.Macros);
}
