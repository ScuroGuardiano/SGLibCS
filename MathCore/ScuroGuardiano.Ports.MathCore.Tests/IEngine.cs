// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Tests;

/// <summary>Lets one test class run against both engines (see the Native*/Wasm* subclasses).</summary>
public interface IEngine
{
    static abstract ILatexToMathML Create(MathCoreOptions? options = null);

    static abstract string ToMathML(string latex, MathDisplay display = MathDisplay.Inline);

    static abstract ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline);
}
