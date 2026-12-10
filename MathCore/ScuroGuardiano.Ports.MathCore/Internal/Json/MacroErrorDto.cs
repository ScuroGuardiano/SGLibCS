// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Internal.Json;

/// <summary>An invalid configuration macro (<c>MacroErrorJson</c> in Rust).</summary>
internal sealed record MacroErrorDto(int Index, string Name, string Definition, LatexError Error)
{
    public MacroDefinitionException ToException() => new(Index, Name, Definition, Error);
}
