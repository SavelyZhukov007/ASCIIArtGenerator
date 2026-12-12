using System.Globalization;
using System.Xml;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Export;

internal static class SvgExporter
{
    private const string Namespace = "http://www.w3.org/2000/svg";
    private const int CellWidth = 8;
    private const int CellHeight = 16;

    public static void Write(AsciiArt art, Stream output)
    {
        using var writer = XmlWriter.Create(output);
        writer.WriteStartElement("svg", Namespace);
        long width = (long)art.Width * CellWidth, height = (long)art.Height * CellHeight;
        writer.WriteAttributeString("viewBox", FormattableString.Invariant($"0 0 {width} {height}"));
        writer.WriteAttributeString("width", Number(width));
        writer.WriteAttributeString("height", Number(height));
        if (art.Options.Background is int background)
        {
            writer.WriteStartElement("rect", Namespace);
            writer.WriteAttributeString("width", "100%");
            writer.WriteAttributeString("height", "100%");
            writer.WriteAttributeString("fill", $"#{background:X6}");
            writer.WriteEndElement();
        }
        writer.WriteStartElement("g", Namespace);
        writer.WriteAttributeString("font-family", art.Options.Font + ", monospace");
        writer.WriteAttributeString("font-size", "14");

        int y = 0;
        foreach (var row in art.Rows())
        {
            for (int x = 0; x < row.Length; x++)
            {
                var cell = row[x];
                if (cell.Color.A == 0 || string.IsNullOrWhiteSpace(cell.Symbol) || cell.Symbol == "⠀")
                    continue;
                writer.WriteStartElement("text", Namespace);
                writer.WriteAttributeString("x", Number((long)x * CellWidth));
                writer.WriteAttributeString("y", Number((long)y * CellHeight + 13));
                writer.WriteAttributeString("fill", $"#{cell.Color.Argb & 0xFFFFFF:X6}");
                if (cell.Color.A < 255)
                    writer.WriteAttributeString("fill-opacity", (cell.Color.A / 255.0).ToString("0.###", CultureInfo.InvariantCulture));
                writer.WriteString(cell.Symbol);
                writer.WriteEndElement();
            }
            y++;
        }
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static string Number(long number) => number.ToString(CultureInfo.InvariantCulture);
}
