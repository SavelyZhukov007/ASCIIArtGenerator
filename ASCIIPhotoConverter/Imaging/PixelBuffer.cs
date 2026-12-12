using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ASCIIPhotoConverter.Imaging;

internal readonly record struct Pixel(int Argb)
{
    public int A => (Argb >> 24) & 255;
    public int R => (Argb >> 16) & 255;
    public int G => (Argb >> 8) & 255;
    public int B => Argb & 255;
    public int Luminance => (int)(0.299 * R + 0.587 * G + 0.114 * B);

    public Pixel WithRgb(int red, int green, int blue) =>
        new((Argb & unchecked((int)0xFF000000)) |
            Math.Clamp(red, 0, 255) << 16 | Math.Clamp(green, 0, 255) << 8 | Math.Clamp(blue, 0, 255));
}

internal sealed class PixelBuffer(int width, int height, int[] pixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public Pixel this[int x, int y] => new(pixels[y * Width + x]);

    [SupportedOSPlatform("windows")]
    public static PixelBuffer Load(Stream input, ImageOptions options)
    {
        using var source = Decode(input);
        var (width, height) = ScaledSize(source.Width, source.Height, options);
        using var scaled = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(scaled))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(source, 0, 0, width, height);
        }
        return Read(scaled);
    }

    public static (int Width, int Height) ScaledSize(int width, int height, ImageOptions options) =>
        (Math.Max(1, width / options.Scale), Math.Max(1, height / options.Scale / (options.Mode == RenderMode.Braille ? 1 : 2)));

    public static PixelBuffer FromBgra(int width, int height, byte[] bytes, int[]? storage = null)
    {
        var pixels = storage ?? new int[checked(width * height)];
        Buffer.BlockCopy(bytes, 0, pixels, 0, bytes.Length);
        return new PixelBuffer(width, height, pixels);
    }

    [SupportedOSPlatform("windows")]
    private static Bitmap Decode(Stream input)
    {
        try
        {
            return new Bitmap(input);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Не удалось прочитать изображение. Проверьте формат и целостность файла.", ex);
        }
    }

    [SupportedOSPlatform("windows")]
    public static PixelBuffer Read(Bitmap bitmap)
    {
        int width = bitmap.Width, height = bitmap.Height;
        var data = new int[checked(width * height)];
        var rect = new Rectangle(0, 0, width, height);
        var bits = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < height; y++)
                Marshal.Copy(bits.Scan0 + y * bits.Stride, data, y * width, width);
        }
        finally
        {
            bitmap.UnlockBits(bits);
        }
        return new PixelBuffer(width, height, data);
    }

    internal void ReturnTo(System.Buffers.ArrayPool<int> pool) => pool.Return(pixels);

    public PixelBuffer Resize(int width, int height, int[]? storage = null, int jobs = 1)
    {
        var output = storage ?? new int[checked(width * height)];
        if (width == Width && height == Height)
        {
            Array.Copy(pixels, output, checked(width * height));
            return new PixelBuffer(width, height, output);
        }

        var columns = Samples(Width, width);
        var rows = Samples(Height, height);
        void ResizeRow(int y)
        {
            var (top, bottom, vertical) = rows[y];
            for (int x = 0; x < width; x++)
            {
                var (left, right, horizontal) = columns[x];
                int upper = Mix(this[left, top].Argb, this[right, top].Argb, horizontal);
                int lower = Mix(this[left, bottom].Argb, this[right, bottom].Argb, horizontal);
                output[y * width + x] = Mix(upper, lower, vertical);
            }
        }
        if (jobs > 1 && output.Length >= 65_536 && height > 1)
            Parallel.For(0, height, new ParallelOptions { MaxDegreeOfParallelism = jobs }, ResizeRow);
        else
            for (int y = 0; y < height; y++)
                ResizeRow(y);
        return new PixelBuffer(width, height, output);
    }

    private static (int First, int Second, int Weight)[] Samples(int source, int destination)
    {
        var samples = new (int, int, int)[destination];
        for (int i = 0; i < samples.Length; i++)
        {
            double position = Math.Clamp((i + 0.5) * source / destination - 0.5, 0, source - 1);
            int first = (int)position;
            samples[i] = (first, Math.Min(first + 1, source - 1), (int)((position - first) * 256));
        }
        return samples;
    }

    private static int Mix(int a, int b, int weight)
    {
        uint left = unchecked((uint)a), right = unchecked((uint)b);
        const uint pairs = 0x00FF00FF;
        uint rb = (((left & pairs) * (256 - (uint)weight) + (right & pairs) * (uint)weight) >> 8) & pairs;
        uint ag = ((((left >> 8) & pairs) * (256 - (uint)weight) + ((right >> 8) & pairs) * (uint)weight) >> 8) & pairs;
        return unchecked((int)((ag << 8) | rb));
    }

    public void ApplyFilters(ImageOptions options)
    {
        if (!options.Sharpen && !options.Invert && options.Brightness == 0 && options.Contrast == 0)
            return;

        // Один и тот же пересчёт канала для всех пикселей.
        var map = new int[256];
        float contrast = 1 + options.Contrast / 100f;
        float brightness = options.Brightness / 100f;
        for (int i = 0; i < map.Length; i++)
        {
            int value = options.Invert ? 255 - i : i;
            map[i] = (int)((value / 255f * contrast + brightness) * 255f);
        }

        // Для резкости нужны исходные соседи. Остальные фильтры работают на месте.
        int[] result = options.Sharpen ? new int[pixels.Length] : pixels;
        void ApplyRow(int y)
        {
            for (int x = 0; x < Width; x++)
            {
                Pixel pixel = this[x, y];
                if (options.Sharpen && x > 0 && y > 0 && x < Width - 1 && y < Height - 1)
                    pixel = Sharpen(x, y);
                result[y * Width + x] = pixel.WithRgb(map[pixel.R], map[pixel.G], map[pixel.B]).Argb;
            }
        }
        if (options.Jobs > 1 && Height > 1)
            Parallel.For(0, Height, new ParallelOptions { MaxDegreeOfParallelism = options.Jobs }, ApplyRow);
        else
            for (int y = 0; y < Height; y++)
                ApplyRow(y);
        pixels = result;
    }

    private Pixel Sharpen(int x, int y)
    {
        Pixel center = this[x, y], left = this[x - 1, y], right = this[x + 1, y];
        Pixel top = this[x, y - 1], bottom = this[x, y + 1];
        return center.WithRgb(
            5 * center.R - left.R - right.R - top.R - bottom.R,
            5 * center.G - left.G - right.G - top.G - bottom.G,
            5 * center.B - left.B - right.B - top.B - bottom.B);
    }
}
