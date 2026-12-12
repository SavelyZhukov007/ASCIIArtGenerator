using System.Text;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Export;

internal static class AnsiExporter
{
    private const string Reset = "\u001b[0m";

    public static void Write(AsciiArt art, TextWriter writer)
    {
        int background = art.Options.Background ?? 0;
        var line = new StringBuilder();
        foreach (var row in art.Rows())
        {
            line.Clear();
            line.Append("\u001b[48;2;").Append(background >> 16).Append(';')
                .Append((background >> 8) & 255).Append(';').Append(background & 255).Append('m');
            int previous = -1;
            foreach (var cell in row)
            {
                if (cell.Color.A == 0)
                {
                    line.Append(' ');
                    continue;
                }

                int rgb = cell.Color.Argb & 0xFFFFFF;
                if (rgb != previous)
                {
                    line.Append("\u001b[38;2;").Append(cell.Color.R).Append(';')
                        .Append(cell.Color.G).Append(';').Append(cell.Color.B).Append('m');
                    previous = rgb;
                }
                line.Append(cell.Symbol);
            }
            line.Append(Reset);
            writer.Write(line);
            writer.Write('\n');
        }
    }
}
