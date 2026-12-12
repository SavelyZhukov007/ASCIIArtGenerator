using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Export;

[SupportedOSPlatform("windows")]
internal sealed class AnimationRasterizer : IDisposable
{
    private const int CellWidth = 8, CellHeight = 16;
    private readonly ConcurrentDictionary<string, (int Offset, int Coverage)[]> glyphs = new();
    private readonly Bitmap glyph = new(CellWidth, CellHeight);
    private readonly Font font;
    private readonly int[] pixels;
    private readonly int background;

    public int Width { get; }
    public int Height { get; }

    public AnimationRasterizer(AsciiArt art)
    {
        Width = checked(art.Width * CellWidth);
        Height = checked(art.Height * CellHeight);
        pixels = new int[checked(Width * Height)];
        background = art.Options.Background ?? 0;
        font = new Font(art.Options.Font, CellHeight, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public void Write(AsciiArt art, Stream output)
    {
        Array.Fill(pixels, unchecked((int)0xFF000000) | background);
        var rows = art.Rows().ToArray();
        int bgR = background >> 16, bgG = (background >> 8) & 255, bgB = background & 255;
        void WriteRow(int y)
        {
            var row = rows[y];
            int rowOffset = y * Width * CellHeight;
            for (int x = 0; x < row.Length; x++)
            {
                var cell = row[x];
                if (cell.Color.A == 0 || cell.Symbol is " " or "⠀")
                    continue;
                var dots = glyphs.GetOrAdd(cell.Symbol, Rasterize);

                int start = rowOffset + x * CellWidth;
                int red = cell.Color.R, green = cell.Color.G, blue = cell.Color.B;
                foreach (var (offset, coverage) in dots)
                {
                    int alpha = (coverage * cell.Color.A + 127) / 255;
                    pixels[start + offset] = unchecked((int)0xFF000000) |
                        ((red * alpha + bgR * (255 - alpha) + 127) / 255 << 16) |
                        ((green * alpha + bgG * (255 - alpha) + 127) / 255 << 8) |
                        (blue * alpha + bgB * (255 - alpha) + 127) / 255;
                }
            }
        }
        if (art.Options.Jobs > 1 && pixels.Length > 65_536 && rows.Length > 1)
            Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = art.Options.Jobs }, WriteRow);
        else
            for (int y = 0; y < rows.Length; y++)
                WriteRow(y);
        output.Write(MemoryMarshal.AsBytes(pixels.AsSpan()));
    }

    private (int Offset, int Coverage)[] Rasterize(string symbol)
    {
        lock (glyph)
        {
            if (glyphs.TryGetValue(symbol, out var cached))
                return cached;
            using (var graphics = Graphics.FromImage(glyph))
            {
                graphics.Clear(Color.Black);
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.DrawString(symbol, font, Brushes.White, 0, 0, StringFormat.GenericTypographic);
            }
            var dots = new List<(int, int)>();
            for (int y = 0; y < CellHeight; y++)
                for (int x = 0; x < CellWidth; x++)
                    if (glyph.GetPixel(x, y).R is > 0 and var coverage)
                        dots.Add((y * Width + x, coverage));
            return dots.ToArray();
        }
    }

    public void Dispose()
    {
        font.Dispose();
        glyph.Dispose();
    }
}
