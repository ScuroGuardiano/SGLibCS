namespace ScuroGuardiano.LibC.Tests;

/// <summary>Headers a generated C program includes.</summary>
public sealed record CIncludes(string[] Headers, bool GnuSource = false)
{
    public CIncludes(string header, bool gnuSource = false)
        : this([header], gnuSource)
    {
    }

    public static implicit operator CIncludes(string header) => new(header);

    public override string ToString() => string.Join(", ", Headers);
}
