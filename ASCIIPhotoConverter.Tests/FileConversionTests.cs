using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using ASCIIPhotoConverter.Cli;
using Xunit;

namespace ASCIIPhotoConverter.Tests;

[SupportedOSPlatform("windows")]
public class FileConversionTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("ascii tests ");
    private string FilePath(string name) => Path.Combine(folder.FullName, name);
    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void CopyPreservesEncodingAndLineEndings()
    {
        string path = FilePath("оригинал.txt");
        byte[] source = [0xff, 0xfe, 65, 0, 10, 0];
        File.WriteAllBytes(path, source);
        var options = CommandLine.Parse([path]);
        File.WriteAllText(options.OutputPath, "old output");
        Converter.ConvertFile(options);
        Assert.Equal(source, File.ReadAllBytes(options.OutputPath));
    }

    [Theory]
    [InlineData("png")]
    [InlineData("bmp")]
    [InlineData("jpeg")]
    [InlineData("tiff")]
    public void TinyImagesProduceOneCharacterEvenAtMaximumScale(string extension)
    {
        string input = FilePath("pixel." + extension);
        using var bitmap = new Bitmap(1, 1);
        bitmap.SetPixel(0, 0, Color.Black);
        bitmap.Save(input, extension switch
        {
            "bmp" => ImageFormat.Bmp,
            "jpeg" => ImageFormat.Jpeg,
            "tiff" => ImageFormat.Tiff,
            _ => ImageFormat.Png
        });
        using var output = new StringWriter();
        using var error = new StringWriter();
        int result = Program.Run([input, "-s", int.MaxValue.ToString()], TextReader.Null, output, error);
        Assert.True(result == 0, error.ToString());
        Assert.Equal("#\n", File.ReadAllText(FilePath("ascii_pixel.txt")));
        Assert.Contains("#", output.ToString());
    }

    [Fact]
    public void TextImageHasBlackInkOnWhiteBackground()
    {
        string input = FilePath("текст.txt");
        File.WriteAllText(input, "Привет\nASCII");
        var options = CommandLine.Parse([input, "-j"]);
        Converter.ConvertFile(options);
        using var image = new Bitmap(options.OutputPath);
        Assert.Equal(ImageFormat.Png.Guid, image.RawFormat.Guid);
        Assert.Equal(Color.White.ToArgb(), image.GetPixel(0, 0).ToArgb());
        Assert.True(HasInk(image));
    }

    [Fact]
    public void PortraitKeepsTransparentRegionsAfterFilters()
    {
        string input = FilePath("source.png");
        using (var original = new Bitmap(16, 16))
        {
            using (var graphics = Graphics.FromImage(original))
                graphics.FillRectangle(Brushes.Blue, 0, 0, 8, 16);
            original.Save(input, ImageFormat.Png);
        }
        var options = CommandLine.Parse([input, "-u", "-s", "1", "-i", "-q", "-b", "5", "-p", "#"]);
        Converter.ConvertFile(options);
        using var image = new Bitmap(options.OutputPath);
        Assert.Equal(ImageFormat.Png.Guid, image.RawFormat.Guid);
        Assert.True(HasInk(image));
        for (int y = 0; y < image.Height; y++)
            for (int x = image.Width * 3 / 4; x < image.Width; x++)
                Assert.Equal(0, image.GetPixel(x, y).A);
    }

    private static bool HasInk(Bitmap image)
    {
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y) is { A: > 0, B: < 200 })
                    return true;
        return false;
    }

    [Theory]
    [InlineData("input.png")]
    [InlineData("empty.txt")]
    public void FailedConversionLeavesExistingOutputIntact(string name)
    {
        string input = FilePath(name);
        string output = FilePath("result.png");
        File.WriteAllText(input, name.EndsWith(".txt") ? "" : "invalid image");
        File.WriteAllText(output, "previous");
        string flag = name.EndsWith(".txt") ? "-j" : "-u";
        using var error = new StringWriter();
        int code = Program.Run([input, flag, "-o", output], TextReader.Null, TextWriter.Null, error);
        Assert.Equal(1, code);
        Assert.Contains(name.EndsWith(".txt") ? "пуст" : "изображение", error.ToString());
        Assert.Equal("previous", File.ReadAllText(output));
        Assert.Equal(2, folder.GetFiles().Length);
    }
}
