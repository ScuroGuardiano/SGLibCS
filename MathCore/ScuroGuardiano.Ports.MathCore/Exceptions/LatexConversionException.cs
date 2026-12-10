// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Exceptions;

/// <summary>The LaTeX input is invalid. The converter stays usable.</summary>
public sealed class LatexConversionException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    internal LatexConversionException(LatexError error, string latex)
        : base($"Invalid LaTeX at position {error?.Start}: {error?.Message}")
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
        Latex = latex;
    }

    /// <summary>Details of the error.</summary>
    public LatexError Error { get; }

    /// <summary>The input that failed.</summary>
    public string Latex { get; }
}
