namespace ScuroGuardiano.Ports.MathCore;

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
