// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Exceptions;

/// <summary>A macro from <see cref="MathCoreOptions.Macros"/> could not be parsed.</summary>
public sealed class MacroDefinitionException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    internal MacroDefinitionException(int macroIndex, string macroName, string definition, LatexError error)
        : base($"Invalid macro #{macroIndex} '\\{macroName}': {error?.Message}")
    {
        ArgumentNullException.ThrowIfNull(error);
        MacroIndex = macroIndex;
        MacroName = macroName;
        Definition = definition;
        Error = error;
    }

    /// <summary>Index of the macro in <see cref="MathCoreOptions.Macros"/>.</summary>
    public int MacroIndex { get; }

    /// <summary>Name of the offending macro.</summary>
    public string MacroName { get; }

    /// <summary>Its definition. <see cref="LatexError.Start"/>/<see cref="LatexError.End"/> index into this string.</summary>
    public string Definition { get; }

    /// <summary>Details of the error.</summary>
    public LatexError Error { get; }
}
