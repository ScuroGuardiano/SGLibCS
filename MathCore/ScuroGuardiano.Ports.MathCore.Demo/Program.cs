// Usage:
//   ScuroGuardiano.Ports.MathCore.Demo "<latex>" [--block]   print MathML for one formula
//   ScuroGuardiano.Ports.MathCore.Demo --html out.html       render a demo page (open it in a browser)
using System.Net;
using ScuroGuardiano.Ports.MathCore;

if (args is [var latex, ..] && latex != "--html")
{
    var display = args.Contains("--block") ? MathDisplay.Block : MathDisplay.Inline;
    var outcome = Latex.TryToMathML(latex, display);
    return outcome switch
    {
        ConversionResult ok => Print(ok.MathML, 0),
        LatexError err => Print($"error at {err.Start}..{err.End} ({err.Label}): {err.Message}", 1),
        null => 2,
    };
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

using var converter = new LatexToMathML(new()
{
    PrettyPrint = PrettyPrint.Auto,
    Macros = [new("RR", @"\mathbb{R}"), new("vec", @"\mathbf{#1}")],
});

var body = string.Join("\n", converter.ConvertAll(document).Select((outcome, i) =>
{
    var (latex, display) = document[i];
    var rendered = outcome switch
    {
        ConversionResult ok => ok.MathML,
        LatexError err => err.Html,
        null => "",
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
Console.WriteLine($"Wrote {Path.GetFullPath(path)}");
return 0;

static int Print(string text, int code)
{
    (code == 0 ? Console.Out : Console.Error).WriteLine(text);
    return code;
}
