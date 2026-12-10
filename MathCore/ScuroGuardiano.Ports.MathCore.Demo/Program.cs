// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

// Usage:
//   ScuroGuardiano.Ports.MathCore.Demo [--engine native|wasm] "<latex>" [--block]   print MathML for one formula
//   ScuroGuardiano.Ports.MathCore.Demo [--engine native|wasm] --html out.html       render a demo page
using System.Net;
using ScuroGuardiano.Ports.MathCore;

// Both engines implement ILatexToMathML; only the place where the converter is created differs.
var useWasm = false;
if (args is ["--engine", var engine, .. var rest])
{
    useWasm = engine switch
    {
        "wasm" => true,
        "native" => false,
        _ => throw new ArgumentException($"Unknown engine '{engine}' (expected native or wasm)."),
    };
    args = rest;
}

ILatexToMathML Create(MathCoreOptions? options = null) => useWasm
    ? new ScuroGuardiano.Ports.MathCore.Wasm.LatexToMathML(options)
    : new ScuroGuardiano.Ports.MathCore.Native.LatexToMathML(options);

if (args is [var latex, ..] && latex != "--html")
{
    var display = args.Contains("--block") ? MathDisplay.Block : MathDisplay.Inline;
    using var single = Create();
    return single.TryConvert(latex, display, out var ok, out var err)
        ? Print(ok.MathML, 0)
        : Print($"error at {err.Start}..{err.End} ({err.Label}): {err.Message}", 1);
}

LatexSnippet[] document =
[
    new(@"\text{Euler: }e^{i\pi} + 1 = 0"),
    new(@"\begin{equation}\erf(x) = \frac{2}{\sqrt{\pi}} \int_0^x e^{-t^2}\,dt \label{erf}\end{equation}", MathDisplay.Block),
    new(@"\text{Error function used in }\eqref{erf}\text{ and }\eqref{gauss}"),
    new(@"\begin{equation}\int_{-\infty}^{\infty} e^{-x^2}\,dx = \sqrt{\pi} \label{gauss}\end{equation}", MathDisplay.Block),
    new(@"\RR^n \ni \vec{x} = \begin{pmatrix} x_1 \\ \vdots \\ x_n \end{pmatrix}", MathDisplay.Block),
    new(@"f(x) = \begin{cases} x^2 & x \ge 0 \\ -x & \text{w przeciwnym razie} \end{cases}", MathDisplay.Block),
    new(@"\frac{1}{2"), // deliberately broken
];

using var converter = Create(new()
{
    PrettyPrint = PrettyPrint.Auto,
    Macros = [new("RR", @"\mathbb{R}"), new("vec", @"\mathbf{#1}")],
});

var body = string.Join("\n", converter.ConvertAll(document).Select((outcome, i) =>
{
    var (latex, display) = document[i];
    var rendered = outcome switch
    {
        ConversionOutcome.Success(var ok) => ok.MathML,
        ConversionOutcome.Failure(var err) => err.Html,
    };
    return $"""
        <section>
          <pre>{WebUtility.HtmlEncode(latex)}</pre>
          {(display == MathDisplay.Block ? rendered : $"<p>{rendered}</p>")}
        </section>
        """;
}));

var path = args is ["--html", var p, ..] ? p : "demo.html";
File.WriteAllText(path, $$"""
    <!DOCTYPE html>
    <html lang="pl">
    <head>
      <meta charset="utf-8">
      <title>ScuroGuardiano.Ports.MathCore demo</title>
      <style>
        body { font-family: system-ui, sans-serif; max-width: 52rem; margin: 2rem auto; line-height: 1.5; }
        math { font-family: "STIX Two Math", "Latin Modern Math", math; font-size: 1.15em; }
        pre { background: #f4f4f4; padding: .5rem; overflow-x: auto; }
        section { border-bottom: 1px solid #ddd; padding: .5rem 0; }
        .math-core-error { color: #b00020; }
      </style>
    </head>
    <body>
      <h1>ScuroGuardiano.Ports.MathCore</h1>
      {{body}}
    </body>
    </html>
    """);
Console.WriteLine($"Wrote {Path.GetFullPath(path)} ({(useWasm ? "wasm" : "native")} engine)");
return 0;

static int Print(string text, int code)
{
    (code == 0 ? Console.Out : Console.Error).WriteLine(text);
    return code;
}
