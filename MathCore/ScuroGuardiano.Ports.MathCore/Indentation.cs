// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Indentation unit used when pretty-printing.</summary>
public readonly record struct Indentation
{
    private Indentation(bool useTabs, int spaces)
    {
        UseTabs = useTabs;
        SpaceCount = spaces;
    }

    /// <summary>Maximum number of spaces permitted per indentation level.</summary>
    public const int MaxSpaceCount = 64;

    /// <summary>Indent with one tab character per level.</summary>
    public static Indentation Tab => new(true, 0);

    /// <summary>Indent with <paramref name="count"/> spaces per level (0 to <see cref="MaxSpaceCount"/>).</summary>
    public static Indentation Spaces(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxSpaceCount);
        return new(false, count);
    }

    /// <summary><see langword="true"/> for <see cref="Tab"/>.</summary>
    public bool UseTabs { get; }

    /// <summary>Spaces per level (0 when <see cref="UseTabs"/>).</summary>
    public int SpaceCount { get; }

    /// <inheritdoc/>
    public override string ToString() => UseTabs ? "Tab" : $"Spaces({SpaceCount})";
}
