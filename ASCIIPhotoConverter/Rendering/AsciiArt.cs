using System.Runtime.Versioning;
using ASCIIPhotoConverter.Imaging;

namespace ASCIIPhotoConverter.Rendering;

internal readonly record struct Cell(string Symbol, Pixel Color);

internal sealed class AsciiArt
{
    private static readonly string[] BrailleSymbols = Enumerable.Range(0x2800, 256).Select(code => ((char)code).ToString()).ToArray();
    private static readonly int[,] BrailleBits = { { 1, 8 }, { 2, 16 }, { 4, 32 }, { 64, 128 } };
    private readonly PixelBuffer image;
    private readonly string[] palette;
    private readonly PatternMatcher? matcher;
    private readonly bool lightOnDark;
    public ImageOptions Options { get; }
    public int Width { get; }
    public int Height { get; }

    [SupportedOSPlatform("windows")]
    public AsciiArt(PixelBuffer image, ImageOptions options, OutputFormat format)
    {
        this.image = image;
        Options = options;
        int background = options.Background ?? (format is OutputFormat.Video or OutputFormat.Gif or OutputFormat.Ansi or OutputFormat.Html
            ? 0x000000 : 0xFFFFFF);
        lightOnDark = background < 0x808080;
        bool reverse = lightOnDark && (options.Background.HasValue ||
            format is OutputFormat.Video or OutputFormat.Gif or OutputFormat.Ansi);

        palette = options.Mode == RenderMode.Braille ? [] : Palette.Select(options, format);
        if (reverse)
            palette = palette.Reverse().ToArray();
        if (options.Mode == RenderMode.Advanced)
            matcher = new PatternMatcher(palette, options.Font, options.Background.HasValue && !lightOnDark);

        (int cellWidth, int cellHeight) = options.Mode switch
        {
            RenderMode.Advanced => (PatternMatcher.Size, PatternMatcher.Size),
            RenderMode.Braille => (2, 4),
            _ => (1, 1)
        };
        Width = (image.Width - 1) / cellWidth + 1;
        Height = (image.Height - 1) / cellHeight + 1;
    }

    public IEnumerable<Cell[]> Rows()
    {
        if (Options.Jobs == 1 || Options.Mode == RenderMode.FloydSteinberg || Height == 1)
        {
            var floyd = Options.Mode == RenderMode.FloydSteinberg ? new FloydSteinberg(image) : null;
            for (int y = 0; y < Height; y++)
                yield return RenderRow(y, floyd);
            yield break;
        }

        // Ограничиваем число готовых строк в памяти и выдаём их в исходном порядке.
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = Options.Jobs };
        for (int start = 0; start < Height;)
        {
            var rows = new Cell[Math.Min(Math.Max(64, Options.Jobs * 4), Height - start)][];
            Parallel.For(0, rows.Length, parallel, index => rows[index] = RenderRow(start + index, null));
            foreach (var row in rows)
                yield return row;
            start += rows.Length;
        }
    }

    private Cell[] RenderRow(int y, FloydSteinberg? floyd)
    {
        floyd?.BeginRow(image, y);
        var row = new Cell[Width];
        for (int x = 0; x < Width; x++)
        {
            if (Options.Mode == RenderMode.Braille)
                row[x] = Braille(x, y);
            else if (matcher != null)
                row[x] = matcher.Match(image, x * PatternMatcher.Size, y * PatternMatcher.Size);
            else
            {
                Pixel pixel = image[x, y];
                string symbol = Options.Mode switch
                {
                    RenderMode.FloydSteinberg => floyd!.QuantizeAndDiffuse(x) ? palette[^1] : palette[0],
                    RenderMode.Bayer => Bayer.IsLight(x, y, pixel.Luminance) ? palette[^1] : palette[0],
                    _ => palette[pixel.Luminance * (palette.Length - 1L) / 255]
                };
                row[x] = new Cell(symbol, pixel);
            }

            if (Options.Foreground is int rgb)
                row[x] = row[x] with { Color = new Pixel((row[x].Color.Argb & unchecked((int)0xFF000000)) | rgb) };
        }
        return row;
    }

    private Cell Braille(int x, int y)
    {
        int mask = 0, red = 0, green = 0, blue = 0, alpha = 0, dots = 0;
        for (int dy = 0; dy < 4 && y * 4 + dy < image.Height; dy++)
        {
            for (int dx = 0; dx < 2 && x * 2 + dx < image.Width; dx++)
            {
                int px = x * 2 + dx, py = y * 4 + dy;
                Pixel pixel = image[px, py];
                int ink = lightOnDark ? pixel.Luminance : 255 - pixel.Luminance;
                if (!Bayer.IsLight(px, py, ink * pixel.A / 255))
                    continue;

                mask |= BrailleBits[dy, dx];
                if (!Options.Foreground.HasValue)
                {
                    red += pixel.R;
                    green += pixel.G;
                    blue += pixel.B;
                }
                alpha += pixel.A;
                dots++;
            }
        }

        if (dots == 0)
            return new Cell("⠀", new Pixel(0));
        int argb = (alpha / dots << 24) | (red / dots << 16) | (green / dots << 8) | blue / dots;
        return new Cell(BrailleSymbols[mask], new Pixel(argb));
    }
}
