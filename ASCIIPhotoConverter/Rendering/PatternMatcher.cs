using System.Drawing;
using System.Drawing.Text;
using System.Runtime.Versioning;
using ASCIIPhotoConverter.Imaging;

namespace ASCIIPhotoConverter.Rendering;

internal sealed class PatternMatcher
{
    public const int Size = 8;
    private readonly List<(string Symbol, int[] Values)> patterns = [];

    [SupportedOSPlatform("windows")]
    public PatternMatcher(string[] palette, string fontName = "Courier New", bool darkInk = false)
    {
        using var font = new Font(fontName, 6);
        using var bitmap = new Bitmap(Size, Size);
        foreach (string symbol in palette.Distinct())
        {
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Black);
                graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
                graphics.DrawString(symbol, font, Brushes.White, 0, 0);
            }
            var buffer = PixelBuffer.Read(bitmap);
            var values = new int[Size * Size];
            for (int i = 0; i < values.Length; i++)
                values[i] = darkInk ? 255 - buffer[i % Size, i / Size].Luminance : buffer[i % Size, i / Size].Luminance;
            patterns.Add((symbol, values));
        }
    }

    public Cell Match(PixelBuffer image, int left, int top)
    {
        Span<int> block = stackalloc int[Size * Size];
        int red = 0, green = 0, blue = 0, alpha = 0;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                // На неполном блоке продолжаем край изображения.
                Pixel p = image[Math.Min(left + x, image.Width - 1), Math.Min(top + y, image.Height - 1)];
                block[y * Size + x] = p.Luminance;
                red += p.R * p.A;
                green += p.G * p.A;
                blue += p.B * p.A;
                alpha += p.A;
            }
        }

        string best = patterns[0].Symbol;
        int minimum = int.MaxValue;
        foreach (var (symbol, values) in patterns)
        {
            // Для поиска минимума расстояния достаточно сравнить суммы квадратов.
            int distance = 0;
            for (int i = 0; i < block.Length && distance < minimum; i++)
            {
                int delta = block[i] - values[i];
                distance += delta * delta;
            }
            if (distance < minimum)
            {
                minimum = distance;
                best = symbol;
            }
        }

        Pixel color = alpha == 0 ? default : new Pixel((alpha / block.Length) << 24)
            .WithRgb(red / alpha, green / alpha, blue / alpha);
        return new Cell(best, color);
    }
}
