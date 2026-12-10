// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Non-fatal issues found during a conversion.</summary>
[Flags]
public enum ConversionWarnings
{
    /// <summary>No warnings.</summary>
    None = 0,

    /// <summary>An <c>\eqref</c> pointed at a label that does not exist.</summary>
    UndefinedReferences = 1,

    /// <summary>Unknown commands were rendered as text (only with <see cref="MathCoreOptions.IgnoreUnknownCommands"/>).</summary>
    UnknownCommands = 2,
}
