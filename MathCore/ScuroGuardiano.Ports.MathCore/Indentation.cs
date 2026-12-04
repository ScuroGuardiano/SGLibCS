namespace ScuroGuardiano.Ports.MathCore;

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
