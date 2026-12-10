// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>A custom macro, equivalent to <c>\newcommand{\Name}{Definition}</c>; use <c>#1</c>, <c>#2</c>… for arguments.</summary>
/// <param name="Name">Macro name without the leading backslash, e.g. <c>RR</c>.</param>
/// <param name="Definition">Replacement LaTeX, e.g. <c>\mathbb{R}</c>.</param>
public readonly record struct LatexMacro(string Name, string Definition);
