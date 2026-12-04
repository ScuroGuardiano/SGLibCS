using System.Buffers;
using System.Text.Json;

namespace ScuroGuardiano.Ports.MathCore.Internal;

/// <summary>
/// JSON contract with the Rust shim (<c>ConfigDto</c>, <c>SnippetDto</c>, error payloads in
/// <c>rust/shim/src/lib.rs</c>), shared by both engines. Written by hand with <see cref="Utf8JsonWriter"/>/<see cref="JsonDocument"/>,
/// so it needs no reflection and stays trimming/AOT-safe.
/// </summary>
internal static class JsonContract
{
    public static byte[] SerializeConfig(MathCoreOptions o)
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("prettyPrint", o.PrettyPrint switch
            {
                PrettyPrint.Never => "never",
                PrettyPrint.Always => "always",
                PrettyPrint.Auto => "auto",
                _ => throw new ArgumentOutOfRangeException(nameof(o), o.PrettyPrint, "Unknown PrettyPrint value."),
            });
            w.WriteBoolean("xmlNamespace", o.XmlNamespace);
            w.WriteBoolean("ignoreUnknownCommands", o.IgnoreUnknownCommands);
            w.WriteBoolean("annotation", o.Annotation);
            w.WriteBoolean("allowUnreliableRendering", o.AllowUnreliableRendering);
            w.WriteBoolean("globalGroup", o.GlobalGroup);
            w.WriteString("unicodeSubstitution", o.UnicodeSubstitution switch
            {
                UnicodeSubstitution.Never => "never",
                UnicodeSubstitution.Conventional => "conventional",
                _ => throw new ArgumentOutOfRangeException(nameof(o), o.UnicodeSubstitution, "Unknown UnicodeSubstitution value."),
            });
            if (o.UnknownCommandCssClass is { } css)
            {
                w.WriteString("unknownCommandCssClass", css);
            }

            w.WriteBoolean("indentWithTabs", o.Indentation.UseTabs);
            w.WriteNumber("indentSpaces", o.Indentation.SpaceCount);
            if (o.MaxExpansions is { } max)
            {
                w.WriteNumber("maxExpansions", max);
            }

            w.WriteString("idPrefix", o.IdPrefix);
            w.WriteStartArray("macros");
            foreach (var (name, definition) in o.Macros)
            {
                w.WriteStartArray();
                w.WriteStringValue(name);
                w.WriteStringValue(definition);
                w.WriteEndArray();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    public static ArrayBufferWriter<byte> SerializeSnippets(IEnumerable<LatexSnippet> snippets, out int count)
    {
        var buffer = new ArrayBufferWriter<byte>(1024);
        count = 0;
        using var w = new Utf8JsonWriter(buffer);
        w.WriteStartArray();
        foreach (var (latex, display) in snippets)
        {
            ArgumentNullException.ThrowIfNull(latex, nameof(snippets));
            w.WriteStartObject();
            w.WriteString("latex", latex);
            w.WriteBoolean("block", display == MathDisplay.Block);
            w.WriteEndObject();
            count++;
        }

        w.WriteEndArray();
        w.Flush();
        return buffer;
    }

    public static LatexError ParseLatexError(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        return ReadLatexError(doc.RootElement);
    }

    public static MacroDefinitionException ParseMacroError(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        return new MacroDefinitionException(
            root.GetProperty("index").GetInt32(),
            root.GetProperty("name").GetString() ?? "",
            root.GetProperty("definition").GetString() ?? "",
            ReadLatexError(root.GetProperty("error")));
    }

    public static ConversionOutcome[] ParseOutcomes(byte[] json, int expectedCount)
    {
        using var doc = JsonDocument.Parse(json);
        var array = doc.RootElement;
        if (array.GetArrayLength() != expectedCount)
        {
            throw new InvalidOperationException(
                $"math-core returned {array.GetArrayLength()} results for {expectedCount} snippets.");
        }

        var outcomes = new ConversionOutcome[expectedCount];
        var i = 0;
        foreach (var item in array.EnumerateArray())
        {
            outcomes[i++] = item.TryGetProperty("error", out var error)
                ? ReadLatexError(error)
                : new ConversionResult(
                    item.GetProperty("mathml").GetString() ?? "",
                    (ConversionWarnings)item.GetProperty("warnings").GetInt32());
        }

        return outcomes;
    }

    private static LatexError ReadLatexError(JsonElement e) => new(
        e.GetProperty("message").GetString() ?? "",
        e.GetProperty("label").GetString() ?? "",
        e.GetProperty("start").GetInt32(),
        e.GetProperty("end").GetInt32(),
        e.GetProperty("html").GetString() ?? "");
}
