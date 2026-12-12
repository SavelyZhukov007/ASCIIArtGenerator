using System.Drawing;
using System.Runtime.Versioning;
using System.Text;
using ASCIIPhotoConverter.Export;
using ASCIIPhotoConverter.Imaging;
using ASCIIPhotoConverter.Rendering;
using Xunit;

namespace ASCIIPhotoConverter.Tests;

[SupportedOSPlatform("windows")]
public class RenderingTests
{
    private static readonly int Black = Color.Black.ToArgb();
    private static readonly int White = Color.White.ToArgb();

    private static string Render(PixelBuffer pixels, ImageOptions options, OutputFormat format = OutputFormat.Text)
    {
        using var stream = new MemoryStream();
        TextExporter.Write(new AsciiArt(pixels, options, format), stream, format);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void StandardUsesLuminanceAndKeepsTrailingSpace()
    {
        var pixels = new PixelBuffer(4, 1, [Black, Color.Red.ToArgb(), Color.Lime.ToArgb(), White]);
        Assert.Equal("#%; \n", Render(pixels, new()));
        Assert.Equal("😀😀😀 \n", Render(pixels, new(Palette: " 😀")));
    }

    [Fact]
    public void BayerThresholdsMapBlackAndWhiteAndSplitMidtones()
    {
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                Assert.False(Bayer.IsLight(x, y, 0));
                Assert.True(Bayer.IsLight(x, y, 255));
                Assert.Equal((x + y) % 2 == 0, Bayer.IsLight(x, y, 128));
            }
        }
    }

    [Fact]
    public void FloydSteinbergDiffusesToNextRowAndPreservesOriginalColors()
    {
        int gray = Color.FromArgb(120, 120, 120).ToArgb();
        var pixels = new PixelBuffer(4, 2, Enumerable.Repeat(gray, 8).ToArray());
        var options = new ImageOptions(Mode: RenderMode.FloydSteinberg);
        Assert.Equal("# # \n # #\n", Render(pixels, options));
        Assert.Equal(gray, pixels[1, 0].Argb);
        Assert.Contains("color:#787878;\"> </span>", Render(pixels, options, OutputFormat.Html));
    }

    [Theory]
    [InlineData(1, 1, 1, 1)]
    [InlineData(8, 8, 1, 1)]
    [InlineData(16, 8, 2, 1)]
    [InlineData(17, 9, 3, 2)]
    public void AdvancedIncludesEdges(int width, int height, int columns, int rows)
    {
        var pixels = new PixelBuffer(width, height, Enumerable.Repeat(Black, width * height).ToArray());
        string result = Render(pixels, new(Mode: RenderMode.Advanced));
        Assert.Equal(string.Concat(Enumerable.Repeat(new string(' ', columns) + "\n", rows)), result);
    }

    [Fact]
    public void HtmlUsesSelectedAlgorithmAndEscapesSymbolsOnlyInMarkup()
    {
        var pixels = new PixelBuffer(2, 1, [Black, White]);
        var options = new ImageOptions(Palette: "<&", Mode: RenderMode.Bayer);
        Assert.Equal("&<\n", Render(pixels, options));
        string fragment = Render(pixels, options, OutputFormat.ColorText);
        Assert.Equal("<span style=\"color:#000000;\">&amp;</span><span style=\"color:#FFFFFF;\">&lt;</span>\n", fragment);
        string page = Render(pixels, options, OutputFormat.Html);
        Assert.Contains("charset=\"utf-8\"", page);
        Assert.Contains(fragment, page);
        Assert.NotEqual(Render(pixels, new(), OutputFormat.Html),
            Render(pixels, new(Mode: RenderMode.Super), OutputFormat.Html));
    }

    [Fact]
    public void FiltersKeepAlphaAndSharpenBeforeInverting()
    {
        int center = Color.FromArgb(90, 100, 120, 200).ToArgb();
        var pixels = new PixelBuffer(3, 3, [Black, Black, Black, Black, center, Black, Black, Black, 0]);
        pixels.ApplyFilters(new ImageOptions(Sharpen: true, Invert: true, Brightness: 10, Contrast: -10));
        Assert.Equal(Color.FromArgb(90, 25, 25, 25).ToArgb(), pixels[1, 1].Argb);
        Assert.Equal(0, pixels[2, 2].A);
        Assert.Equal(255, pixels[0, 0].R);
    }
}
