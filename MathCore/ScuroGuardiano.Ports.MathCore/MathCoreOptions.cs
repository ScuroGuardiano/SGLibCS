namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Whether a formula is rendered inline (<c>$…$</c>) or as a block (<c>$$…$$</c>).</summary>
public enum MathDisplay
{
    /// <summary>Inline equation, like <c>$…$</c> in LaTeX.</summary>
    Inline,

    /// <summary>Block ("display style") equation, like <c>$$…$$</c> in LaTeX. Adds <c>display="block"</c>.</summary>
    Block,
}

/// <summary>Pretty-printing (newlines and indentation) of the MathML output.</summary>
public enum PrettyPrint
{
    /// <summary>Never pretty-print.</summary>
    Never,

    /// <summary>Always pretty-print.</summary>
    Always,

    /// <summary>Pretty-print block equations only.</summary>
    Auto,
}

/// <summary>Whether commands such as <c>\coloneqq</c> become dedicated Unicode symbols (<c>≔</c>).</summary>
public enum UnicodeSubstitution
{
    /// <summary>Never substitute; compose the symbol from simpler ones (<c>:</c> + <c>=</c>).</summary>
    Never,

    /// <summary>Substitute wherever the LaTeX <c>unicode-math</c> package would. The default.</summary>
    Conventional,
}

/// <summary>Indentation unit used when pretty-printing.</summary>
public readonly record struct Indentation
{
    private Indentation(bool useTabs, int spaces)
    {
        UseTabs = useTabs;
        SpaceCount = spaces;
    }

    /// <summary>Indent with one tab character per level.</summary>
    public static Indentation Tab => new(true, 0);

    /// <summary>Indent with <paramref name="count"/> spaces per level.</summary>
    public static Indentation Spaces(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return new(false, count);
    }

    /// <summary><see langword="true"/> for <see cref="Tab"/>.</summary>
    public bool UseTabs { get; }

    /// <summary>Spaces per level (0 when <see cref="UseTabs"/>).</summary>
    public int SpaceCount { get; }

    /// <inheritdoc/>
    public override string ToString() => UseTabs ? "Tab" : $"Spaces({SpaceCount})";
}

/// <summary>A custom macro, equivalent to <c>\newcommand{\Name}{Definition}</c>; use <c>#1</c>, <c>#2</c>… for arguments.</summary>
/// <param name="Name">Macro name without the leading backslash, e.g. <c>RR</c>.</param>
/// <param name="Definition">Replacement LaTeX, e.g. <c>\mathbb{R}</c>.</param>
public readonly record struct LatexMacro(string Name, string Definition);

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

    /// <summary>CSS class for unknown commands (with <see cref="IgnoreUnknownCommands"/>). <see langword="null"/> = <c>math-core-unknown-cmd</c>.</summary>
    public string? UnknownCommandCssClass { get; init; }

    /// <summary>Indentation used when pretty-printing. Default: 4 spaces.</summary>
    public Indentation Indentation { get; init; } = Indentation.Spaces(4);

    /// <summary>How many macro expansions one snippet may perform (guards against <c>\def\a{\a}</c>). <see langword="null"/> = 1000.</summary>
    public int? MaxExpansions { get; init; }

    /// <summary>Prefix for every generated <c>id</c> attribute (not URL-escaped).</summary>
    public string IdPrefix { get; init; } = "";

    /// <summary>Predefined macros. A macro may use any other macro of the list, in any order.</summary>
    public IReadOnlyList<LatexMacro> Macros { get; init; } = [];

    /// <summary>Throws if a property has an invalid value. Converters call this on construction.</summary>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(IdPrefix);
        ArgumentNullException.ThrowIfNull(Macros);
        if (MaxExpansions is { } max)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(max, nameof(MaxExpansions));
        }

        foreach (var macro in Macros)
        {
            if (macro.Name is null || macro.Definition is null)
            {
                throw new ArgumentException("Macro names and definitions must not be null.", nameof(Macros));
            }
        }
    }
}
