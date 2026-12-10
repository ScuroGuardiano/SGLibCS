// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Tests;

public sealed class NativeEngine : IEngine
{
    public static ILatexToMathML Create(MathCoreOptions? options = null) => new Native.LatexToMathML(options);

    public static string ToMathML(string latex, MathDisplay display = MathDisplay.Inline) => Native.Latex.ToMathML(latex, display);

    public static ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline) => Native.Latex.TryToMathML(latex, display);
}
