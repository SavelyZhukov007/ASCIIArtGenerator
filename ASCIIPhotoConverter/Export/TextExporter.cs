using System.Text;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Export;

internal static class TextExporter
{
    private const string Header = """
        <!DOCTYPE html>
        <html>
        <head>
        <meta charset="utf-8">
        <title>ASCII Art</title>
        <style>
        body { margin: 0; background: #000; }
        pre { margin: 0; font: 12px/1 'Courier New', monospace; }
        </style>
        </head>
        <body>
        <pre>
        """;

    public static void Write(AsciiArt art, Stream output, OutputFormat format)
    {
        using var writer = new StreamWriter(output, leaveOpen: true) { NewLine = "\n" };
        if (format == OutputFormat.Html)
        {
            string background = (art.Options.Background ?? 0).ToString("X6");
            string font = art.Options.Font == "Courier New" ? art.Options.Font :
                string.Concat(art.Options.Font.EnumerateRunes().Select(rune => $"\\{rune.Value:X} "));
            writer.WriteLine(Header.Replace("background: #000", $"background: #{background}")
                .Replace("Courier New", font));
        }

        var line = new StringBuilder(art.Width);
        foreach (var row in art.Rows())
        {
            line.Clear();
            foreach (var cell in row)
            {
                if (format == OutputFormat.Text)
                {
                    line.Append(cell.Symbol);
                    continue;
                }

                int rgb = cell.Color.Argb & 0xFFFFFF;
                line.Append($"<span style=\"color:#{rgb:X6};\">");
                line.Append(Escape(cell.Symbol)).Append("</span>");
            }
            writer.WriteLine(line);
        }

        if (format == OutputFormat.Html)
            writer.Write("</pre>\n</body>\n</html>");
    }

    private static string Escape(string symbol) => symbol switch
    {
        "&" => "&amp;",
        "<" => "&lt;",
        ">" => "&gt;",
        "\"" => "&quot;",
        "'" => "&#39;",
        _ => symbol
    };
}
