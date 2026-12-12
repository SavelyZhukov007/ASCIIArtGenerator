using ASCIIPhotoConverter.Cli;
using Xunit;

namespace ASCIIPhotoConverter.Tests;

public class CommandLineTests
{
    [Theory]
    [InlineData("photo.JPG", "", "ascii_photo.txt")]
    [InlineData("photo.jpeg", "-c", "ascii_photo.txt")]
    [InlineData("photo.png", "-h", "ascii_photo.html")]
    [InlineData("photo.tiff", "-u", "ascii_portrait_photo.png")]
    [InlineData("photo.tif", "-u", "ascii_portrait_photo.png")]
    [InlineData("photo.bmp", "-i", "ascii_photo.txt")]
    [InlineData("photo.txt", "", "output_photo.txt")]
    [InlineData("photo.txt", "-j", "text_photo.png")]
    public void DefaultOutputIsNextToInput(string file, string flag, string expected)
    {
        string input = Path.Combine("folder", file);
        var options = CommandLine.Parse(flag == "" ? [input] : [input, flag]);
        Assert.Equal(Path.Combine("folder", expected), options.OutputPath);
        Assert.Equal(4, options.Image.Scale);
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("-u")]
    public void ExplicitFormatIsIndependentOfFlagOrder(string format)
    {
        var first = CommandLine.Parse(["a.png", format, "-c", "-d", "bayer"]);
        var last = CommandLine.Parse(["a.png", "-D", "BAYER", "-c", format]);
        Assert.Equal(first, last);
        Assert.Equal(format == "-u" ? OutputFormat.Portrait : OutputFormat.Html, first.Format);
        Assert.Equal(RenderMode.Bayer, first.Image.Mode);
    }

    [Theory]
    [InlineData("a.bmp -s 0")]
    [InlineData("a.png -s -1")]
    [InlineData("a.png -s 2147483648")]
    [InlineData("a.png -k 101")]
    [InlineData("a.png -b -101")]
    [InlineData("a.jpg -p")]
    [InlineData("a.jpg -d random")]
    [InlineData("a.jpg -h -u")]
    [InlineData("a.jpg -o -h")]
    [InlineData("a.jpg -x")]
    [InlineData("a.jpg -j")]
    [InlineData("a.txt -i")]
    [InlineData("a.txt -o ./a.txt")]
    [InlineData("a.xyz")]
    public void RejectsInvalidArguments(string arguments) =>
        Assert.Throws<UsageException>(() => CommandLine.Parse(arguments.Split(' ')));

    [Fact]
    public void VideoCanUseQuickModeWithExplicitFrameRateAndMotion()
    {
        var quick = CommandLine.Parse(["clip.mp4", "--quick", "--fps", "60", "--interpolate", "motion"]);
        Assert.True(quick.Quick);
        Assert.True(quick.FpsExplicit);
        Assert.Equal(60, quick.Fps);
        Assert.Equal(FrameInterpolation.Motion, quick.Interpolation);
        Assert.Equal(EncodingSpeed.Fast, quick.Speed);
        Assert.Equal(Math.Clamp(Environment.ProcessorCount, 1, 256), quick.Image.Jobs);

        Assert.False(CommandLine.Parse(["clip.mp4"]).FpsExplicit);
        Assert.Throws<UsageException>(() => CommandLine.Parse(["photo.png", "--quick"]));
    }

    [Fact]
    public void InteractiveInputPreservesSpacesAndLongOptionLists()
    {
        var folder = Directory.CreateTempSubdirectory("cli tests ");
        try
        {
            string text = Path.Combine(folder.FullName, "a b.txt");
            File.WriteAllText(text, "abc");
            using var input = new StringReader($"\"{text}\"\n-o \"a b.png\" -j\n\n");
            var options = Interactive.Read(input, TextWriter.Null);
            Assert.Equal(CommandLine.Parse([text, "-o", "a b.png", "-j"]), options);

            string imagePath = Path.ChangeExtension(text, ".png");
            File.WriteAllBytes(imagePath, []);
            string flags = string.Concat(Enumerable.Repeat("-i ", 22));
            using var args = new StringReader($"{imagePath}\n{flags}\n-p \" .# \" -b -20\n\n");
            var image = Interactive.Read(args, TextWriter.Null);
            Assert.NotNull(image);
            Assert.Equal(" .# ", image.Image.Palette);
            Assert.Equal(-20, image.Image.Brightness);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void EndOfInputTerminatesInteractiveMode() =>
        Assert.Null(Interactive.Read(TextReader.Null, TextWriter.Null));

    [Fact]
    public void ReportsExitCodesAndHelp()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.Equal(0, Program.Run(["--help"], TextReader.Null, output, error));
        Assert.Contains("floyd-steinberg", output.ToString());
        Assert.Equal(2, Program.Run(["a.png", "-s", "0"], TextReader.Null, output, error));
        Assert.Contains("-s", error.ToString());
        Assert.Equal(1, Program.Run([$"{Guid.NewGuid()}.txt"], TextReader.Null, output, error));
    }
}
