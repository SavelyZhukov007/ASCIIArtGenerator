using System.Drawing;
using System.Runtime.Versioning;
using System.Text;
using System.Xml.Linq;
using ASCIIPhotoConverter.Export;
using ASCIIPhotoConverter.Imaging;
using ASCIIPhotoConverter.Rendering;
using Xunit;

namespace ASCIIPhotoConverter.Tests;

[SupportedOSPlatform("windows")]
public class ExtendedRenderingTests
{
    [Fact]
    public void BrailleKeepsDotPositionsAndPartialCells()
    {
        int white = Color.White.ToArgb(), black = Color.Black.ToArgb();
        var image = new PixelBuffer(3, 5,
        [
            black, white, white,
            white, black, white,
            white, white, white,
            black, black, black,
            white, white, black
        ]);
        var rows = new AsciiArt(image, new(Mode: RenderMode.Braille), OutputFormat.Text).Rows().ToArray();
        Assert.Equal(["⣑", "⡀"], rows[0].Select(cell => cell.Symbol));
        Assert.Equal(["⠀", "⠁"], rows[1].Select(cell => cell.Symbol));
    }

    [Fact]
    public void ParallelRenderingAndFiltersKeepSerialResults()
    {
        int[] source = Enumerable.Range(0, 221)
            .Select(i => Color.FromArgb(255, i, 255 - i, i / 2).ToArgb()).ToArray();
        var serial = new PixelBuffer(13, 17, [..source]);
        var parallel = new PixelBuffer(13, 17, [..source]);
        var options = new ImageOptions(Mode: RenderMode.Braille, Sharpen: true, Contrast: 18);
        serial.ApplyFilters(options);
        parallel.ApplyFilters(options with { Jobs = 4 });
        Assert.Equal(new AsciiArt(serial, options, OutputFormat.Ansi).Rows().SelectMany(row => row),
            new AsciiArt(parallel, options with { Jobs = 4 }, OutputFormat.Ansi).Rows().SelectMany(row => row));
    }

    [Fact]
    public void DensitySortUsesRenderedInkAndKeepsSpaceLast()
    {
        var palette = GlyphDensity.Sort("Consolas", [" ", "W", "."]);
        Assert.Equal(["W", ".", " "], palette);
    }

    [Fact]
    public void SvgEscapesGlyphsAndAnsiWritesRgb()
    {
        var image = new PixelBuffer(1, 1, [Color.FromArgb(128, 12, 34, 56).ToArgb()]);
        var options = new ImageOptions(Palette: "<");

        using var buffer = new MemoryStream();
        SvgExporter.Write(new AsciiArt(image, options, OutputFormat.Svg), buffer);
        var svg = XDocument.Parse(Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF'));
        XNamespace ns = "http://www.w3.org/2000/svg";
        var glyph = Assert.Single(svg.Descendants(ns + "text"));
        Assert.Equal("<", glyph.Value);
        Assert.Equal("#0C2238", (string?)glyph.Attribute("fill"));
        Assert.Equal("0.502", (string?)glyph.Attribute("fill-opacity"));

        using var writer = new StringWriter();
        AnsiExporter.Write(new AsciiArt(image, options, OutputFormat.Ansi), writer);
        Assert.Contains("\u001b[38;2;12;34;56m<\u001b[0m", writer.ToString());
    }
}
