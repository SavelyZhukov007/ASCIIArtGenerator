using ASCIIPhotoConverter.Imaging;

namespace ASCIIPhotoConverter.Rendering;

internal static class Bayer
{
    private static readonly int[,] Matrix =
    {
        {  0,  8,  2, 10 },
        { 12,  4, 14,  6 },
        {  3, 11,  1,  9 },
        { 15,  7, 13,  5 }
    };

    public static bool IsLight(int x, int y, int luminance) =>
        luminance * 16 > (Matrix[y % 4, x % 4] + 0.5) * 255;
}

internal sealed class FloydSteinberg
{
    private Pixel[] current;
    private Pixel[] next;

    public FloydSteinberg(PixelBuffer image)
    {
        current = new Pixel[image.Width];
        next = new Pixel[image.Width];
        LoadRow(image, 0);
    }

    public void BeginRow(PixelBuffer image, int y)
    {
        (current, next) = (next, current);
        if (y + 1 < image.Height)
            LoadRow(image, y + 1);
    }

    private void LoadRow(PixelBuffer image, int y)
    {
        for (int x = 0; x < image.Width; x++)
            next[x] = image[x, y];
    }

    public bool QuantizeAndDiffuse(int x)
    {
        int gray = current[x].Luminance;
        bool light = gray >= 128;
        int error = gray - (light ? 255 : 0);
        Spread(current, x + 1, error * 7 / 16);
        Spread(next, x - 1, error * 3 / 16);
        Spread(next, x, error * 5 / 16);
        Spread(next, x + 1, error / 16);
        return light;
    }

    // Ограничиваем каждый канал после каждого шага, как в исходной версии.
    private static void Spread(Pixel[] row, int x, int delta)
    {
        if (x < 0 || x >= row.Length)
            return;
        Pixel p = row[x];
        row[x] = p.WithRgb(p.R + delta, p.G + delta, p.B + delta);
    }
}
