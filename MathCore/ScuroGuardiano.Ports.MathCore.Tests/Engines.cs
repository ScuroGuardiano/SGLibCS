namespace ScuroGuardiano.Ports.MathCore.Tests;

/// <summary>Lets one test class run against both engines (see the Native*/Wasm* subclasses).</summary>
public interface IEngine
{
    static abstract ILatexToMathML Create(MathCoreOptions? options = null);

    static abstract string ToMathML(string latex, MathDisplay display = MathDisplay.Inline);

    static abstract ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline);
}

public sealed class NativeEngine : IEngine
{
    public static ILatexToMathML Create(MathCoreOptions? options = null) => new Native.LatexToMathML(options);

    public static string ToMathML(string latex, MathDisplay display = MathDisplay.Inline) => Native.Latex.ToMathML(latex, display);

    public static ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline) => Native.Latex.TryToMathML(latex, display);
}

public sealed class WasmEngine : IEngine
{
    public static ILatexToMathML Create(MathCoreOptions? options = null) => new Wasm.LatexToMathML(options);

    public static string ToMathML(string latex, MathDisplay display = MathDisplay.Inline) => Wasm.Latex.ToMathML(latex, display);

    public static ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline) => Wasm.Latex.TryToMathML(latex, display);
}
