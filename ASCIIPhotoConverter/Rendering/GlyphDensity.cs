using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.Versioning;

namespace ASCIIPhotoConverter.Rendering;

[SupportedOSPlatform("windows")]
internal static class GlyphDensity
{
    private const int Size = 72;
    private static readonly ConcurrentDictionary<(string Font, string Symbols), string[]> Cache = new();

    public static string[] Sort(string font, string[] symbols) =>
        Cache.GetOrAdd((font, string.Concat(symbols)), key => Measure(key.Font, symbols));

    private static string[] Measure(string name, string[] symbols)
    {
        using var font = new Font(name, 32, FontStyle.Regular, GraphicsUnit.Pixel);
        using var bitmap = new Bitmap(Size, Size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        return symbols.Distinct().OrderByDescending(symbol =>
        {
            graphics.Clear(Color.White);
            graphics.DrawString(symbol, font, Brushes.Black, 0, 0, StringFormat.GenericTypographic);
            graphics.Flush();
            int ink = 0;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    ink += 255 - bitmap.GetPixel(x, y).R;
            return ink;
        }).ToArray();
    }
}
