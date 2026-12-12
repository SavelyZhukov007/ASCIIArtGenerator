using System.Text;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Export;

internal sealed class TerminalPreview(TextWriter output)
{
    private readonly StringBuilder update = new();
    private Cell[][] previous = [];
    private int? background;

    public void Draw(AsciiArt art)
    {
        var next = art.Rows().ToArray();
        int fill = art.Options.Background ?? 0;
        bool geometryChanged = next.Length != previous.Length || next[0].Length != previous[0].Length || fill != background;
        update.Clear();
        if (geometryChanged)
        {
            update.Append("\u001b[0m\u001b[2J");
            AppendColor(48, fill);
        }

        int lastColor = -1;
        for (int y = 0; y < next.Length; y++)
        {
            var row = next[y];
            Cell[]? old = geometryChanged ? null : previous[y];
            if (old is not null)
            {
                for (int x = 0; x < row.Length; x++)
                    if (NearlyEqual(row[x], old[x]))
                        row[x] = old[x];
            }

            for (int x = 0; x < row.Length;)
            {
                if (old is not null && row[x] == old[x])
                {
                    x++;
                    continue;
                }

                int end = row.Length;
                if (old is not null)
                {
                    end = x + 1;
                    for (int candidate = end; candidate < row.Length && candidate - end < 3; candidate++)
                        if (row[candidate] != old[candidate])
                            end = candidate + 1;
                }

                update.Append("\u001b[").Append(y + 1).Append(';').Append(x + 1).Append('H');
                for (; x < end; x++)
                {
                    Cell cell = row[x];
                    if (IsBlank(cell))
                    {
                        update.Append(' ');
                        continue;
                    }
                    int rgb = cell.Color.Argb & 0xFFFFFF;
                    if (rgb != lastColor)
                    {
                        AppendColor(38, rgb);
                        lastColor = rgb;
                    }
                    update.Append(cell.Symbol);
                }
            }
        }

        if (update.Length > 0)
        {
            output.Write(update.ToString());
            output.Flush();
        }
        background = fill;
        previous = next;
    }

    private static bool IsBlank(Cell cell) => cell.Color.A == 0 || cell.Symbol is " " or "⠀";

    private static bool NearlyEqual(Cell current, Cell previous) =>
        (IsBlank(current) && IsBlank(previous)) ||
        (current.Symbol == previous.Symbol && current.Color.A != 0 && previous.Color.A != 0 &&
            Math.Abs(current.Color.R - previous.Color.R) <= 5 && Math.Abs(current.Color.G - previous.Color.G) <= 5 &&
            Math.Abs(current.Color.B - previous.Color.B) <= 5);

    private void AppendColor(int command, int rgb) =>
        update.Append("\u001b[").Append(command).Append(";2;").Append(rgb >> 16).Append(';')
            .Append((rgb >> 8) & 255).Append(';').Append(rgb & 255).Append('m');
}
