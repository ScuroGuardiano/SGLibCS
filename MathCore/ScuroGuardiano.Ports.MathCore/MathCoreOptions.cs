// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Configuration of an <see cref="ILatexToMathML"/> converter (either engine). Mirrors math-core's <c>MathCoreConfig</c>.</summary>
public sealed record MathCoreOptions
{
    /// <summary>The default configuration.</summary>
    public static MathCoreOptions Default { get; } = new();

    /// <summary>Pretty-printing of the output. Default: <see cref="PrettyPrint.Never"/>.</summary>
    public PrettyPrint PrettyPrint { get; init; } = PrettyPrint.Never;

    /// <summary>Emit <c>xmlns="http://www.w3.org/1998/Math/MathML"</c> on the <c>&lt;math&gt;</c> element.</summary>
    public bool XmlNamespace { get; init; }

    /// <summary>Render unknown commands as red text (and report <see cref="ConversionWarnings.UnknownCommands"/>) instead of failing.</summary>
    public bool IgnoreUnknownCommands { get; init; }

    /// <summary>Wrap the output in <c>&lt;semantics&gt;</c> with an <c>application/x-tex</c> annotation holding the source.</summary>
    public bool Annotation { get; init; }

    /// <summary>Allow commands whose MathML Core output is rendered unreliably by browsers.</summary>
    public bool AllowUnreliableRendering { get; init; }

    /// <summary>
    /// Run conversions in LaTeX's global group, so top-level <c>\newcommand</c>s survive into later
    /// <see cref="ILatexToMathML.ConvertWithGlobalState"/> calls.
    /// </summary>
    public bool GlobalGroup { get; init; }

    /// <summary>Unicode substitution policy. Default: <see cref="MathCore.UnicodeSubstitution.Conventional"/>.</summary>
    public UnicodeSubstitution UnicodeSubstitution { get; init; } = UnicodeSubstitution.Conventional;

    /// <summary>
    /// CSS class list for unknown commands (with <see cref="IgnoreUnknownCommands"/>). <see langword="null"/> = <c>math-core-unknown-cmd</c>.
    /// Multiple classes may be separated by ASCII spaces (<c>' '</c>). Must not contain HTML-special characters
    /// (<c>"</c>, <c>'</c>, <c>&lt;</c>, <c>&gt;</c>, <c>&amp;</c>), control characters, or other whitespace.
    /// </summary>
    public string? UnknownCommandCssClass { get; init; }

    /// <summary>Indentation used when pretty-printing. Default: 4 spaces.</summary>
    public Indentation Indentation { get; init; } = Indentation.Spaces(4);

    /// <summary>How many macro expansions one snippet may perform (guards against <c>\def\a{\a}</c>). <see langword="null"/> = 1000.</summary>
    public int? MaxExpansions { get; init; }

    /// <summary>
    /// Prefix for every generated <c>id</c> and <c>href="#..."</c> attribute (not HTML- or URL-escaped).
    /// Must not contain HTML-special characters (<c>"</c>, <c>'</c>, <c>&lt;</c>, <c>&gt;</c>, <c>&amp;</c>),
    /// whitespace, or control characters.
    /// </summary>
    public string IdPrefix { get; init; } = "";

    /// <summary>Predefined macros. A macro may use any other macro of the list, in any order.</summary>
    public IReadOnlyList<LatexMacro> Macros { get; init; } = [];

    /// <summary>Throws if a property has an invalid value. Converters call this on construction.</summary>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(IdPrefix);
        ArgumentNullException.ThrowIfNull(Macros);
        if (!Enum.IsDefined(PrettyPrint))
        {
            throw new ArgumentOutOfRangeException(nameof(PrettyPrint), PrettyPrint, "Unknown PrettyPrint value.");
        }

        if (!Enum.IsDefined(UnicodeSubstitution))
        {
            throw new ArgumentOutOfRangeException(nameof(UnicodeSubstitution), UnicodeSubstitution, "Unknown UnicodeSubstitution value.");
        }

        if (MaxExpansions is { } max)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(max, nameof(MaxExpansions));
        }

        ValidateHtmlAttributeToken(IdPrefix, allowAsciiSpace: false, nameof(IdPrefix));
        if (UnknownCommandCssClass is not null)
        {
            ValidateHtmlAttributeToken(UnknownCommandCssClass, allowAsciiSpace: true, nameof(UnknownCommandCssClass));
        }

        foreach (var macro in Macros)
        {
            if (macro.Name is null || macro.Definition is null)
            {
                throw new ArgumentException("Macro names and definitions must not be null.", nameof(Macros));
            }
        }
    }

    private static void ValidateHtmlAttributeToken(string value, bool allowAsciiSpace, string paramName)
    {
        foreach (var c in value)
        {
            if (c is '"' or '\'' or '<' or '>' or '&' || char.IsControl(c) || (char.IsWhiteSpace(c) && (!allowAsciiSpace || c != ' ')))
            {
                throw new ArgumentException(
                    allowAsciiSpace
                        ? $"{paramName} must not contain HTML-special characters, control characters, or non-space whitespace."
                        : $"{paramName} must not contain HTML-special characters, whitespace, or control characters.",
                    paramName);
            }
        }
    }
}
