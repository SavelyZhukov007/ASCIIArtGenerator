using System.Drawing;
using System.Runtime.Versioning;
using ASCIIPhotoConverter.Cli;
using ASCIIPhotoConverter.Export;
using ASCIIPhotoConverter.Imaging;
using ASCIIPhotoConverter.Media;
using ASCIIPhotoConverter.Rendering;
using Xunit;

namespace ASCIIPhotoConverter.Tests;

[SupportedOSPlatform("windows")]
public class CameraPreviewTests
{
    [Fact]
    public void CameraCanBeStartedWithoutADeviceName()
    {
        var defaults = CommandLine.Parse(["--camera"]);
        Assert.Equal("", defaults.InputPath);
        Assert.Equal(30, defaults.Fps);
        Assert.Equal(10, defaults.Quality);
        Assert.Equal(CameraQuality.DefaultJobs, defaults.Image.Jobs);
        Assert.Equal(RenderMode.Braille, defaults.Image.Mode);
        Assert.Equal(OutputFormat.Ansi, defaults.Format);

        var custom = CommandLine.Parse(["--camera", "Test webcam", "--fps", "24", "-d", "standard", "-b", "0"]);
        Assert.Equal("Test webcam", custom.InputPath);
        Assert.Equal(24, custom.Fps);
        Assert.Equal(RenderMode.Standard, custom.Image.Mode);
        Assert.Equal(0, custom.Image.Brightness);
    }

    [Theory]
    [InlineData(120, 45, 240, 135)]
    [InlineData(240, 15, 106, 60)]
    public void PreviewFitsCurrentTerminal(int columns, int rows, int width, int height)
    {
        var options = new ImageOptions(Scale: 1, Mode: RenderMode.Braille);
        Assert.Equal((width, height), CameraPreview.Fit(960, 540, columns, rows, options));
    }

    [Fact]
    public void PreviewDoesNotClearOrWriteUnchangedFrames()
    {
        using var output = new StringWriter();
        var preview = new TerminalPreview(output);
        var options = new ImageOptions(Palette: "#");
        int gray = Color.FromArgb(120, 120, 120).ToArgb();
        int nearGray = Color.FromArgb(122, 122, 122).ToArgb();
        int red = Color.Red.ToArgb();
        AsciiArt Art(params int[] pixels) => new(new PixelBuffer(pixels.Length, 1, pixels), options, OutputFormat.Ansi);

        preview.Draw(Art(gray, gray, gray));
        Assert.Contains("\u001b[2J", output.ToString());
        output.GetStringBuilder().Clear();

        preview.Draw(Art(gray, nearGray, gray));
        Assert.Empty(output.ToString());

        preview.Draw(Art(gray, red, gray));
        Assert.Equal(TerminalPreview.BeginUpdate + "\u001b[1;2H\u001b[38;2;255;0;0m#" + TerminalPreview.EndUpdate,
            output.ToString());

        output.GetStringBuilder().Clear();
        preview.Draw(Art(gray));
        Assert.Contains("\u001b[2J", output.ToString());
    }

    [Fact]
    public void DensePreviewGroupsSimilarColorsWithoutDroppingCells()
    {
        const int width = 512, height = 177;
        var pixels = new int[width * height];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.FromArgb(78 + i % 4, 97 + i % 4, 117 + i % 4).ToArgb();

        using var output = new StringWriter();
        var art = new AsciiArt(new PixelBuffer(width, height, pixels), new(Palette: "#"), OutputFormat.Ansi);
        new TerminalPreview(output).Draw(art, (width, height));
        string frame = output.ToString();
        Assert.Equal(pixels.Length, frame.Count(c => c == '#'));
        Assert.Equal(1, frame.Split("\u001b[38;2;", StringSplitOptions.None).Length - 1);
        Assert.True(frame.Length < pixels.Length * 1.03);
        Assert.StartsWith(TerminalPreview.BeginUpdate, frame);
        Assert.EndsWith(TerminalPreview.EndUpdate, frame);
    }

    [Fact]
    public void LargeViewportsCanUseMoreCellsThanTheCameraFrame()
    {
        var braille = new ImageOptions(Scale: 1, Mode: RenderMode.Braille);
        Assert.Equal((1920, 1080), CameraPreview.Fit(960, 540, 960, 300, braille));
    }

    [Fact]
    public void PreviewCentersImageAfterTerminalResize()
    {
        using var output = new StringWriter();
        var preview = new TerminalPreview(output);
        var art = new AsciiArt(new PixelBuffer(2, 1, [Color.Red.ToArgb(), Color.Red.ToArgb()]),
            new(Palette: "#"), OutputFormat.Ansi);

        preview.Draw(art, (10, 5));
        Assert.Contains("\u001b[3;5H", output.ToString());
        output.GetStringBuilder().Clear();
        preview.Draw(art, (12, 7));
        Assert.Contains("\u001b[4;6H", output.ToString());
    }

    [Fact]
    public void SeparateWindowPassesCameraSettingsWithoutShellParsing()
    {
        var options = CommandLine.Parse(["--camera", "Camera; 2 (USB)", "-b", "15", "--gpu"]);
        string[] args = CameraWindow.Arguments(options, @"C:\Program Files\dotnet\dotnet.exe",
            @"C:\My App\ASCIIPhotoConverter.dll", @"C:\My App").ToArray();

        Assert.Equal(new[] { "-w", "new", "--fullscreen", "new-tab", "--profile", CameraWindow.ProfileId }, args[..6]);
        Assert.Contains(@"C:\My App\ASCIIPhotoConverter.dll", args);
        Assert.Equal(options with { InTerminal = true }, CameraWindow.Decode(args[^1]));
        Assert.True(CommandLine.Parse(["--camera", "--in-terminal"]).InTerminal);
        Assert.Throws<UsageException>(() => CommandLine.Parse(["a.png", "--in-terminal"]));
    }

    [Fact]
    public void CameraQualityLevelsChangeProfileAndWorkingResolution()
    {
        int previousWidth = 0, previousFont = int.MaxValue;
        var profiles = new HashSet<Guid>();
        for (int quality = 1; quality <= CameraQuality.Maximum; quality++)
        {
            var options = CommandLine.Parse(["--camera", "--quality", quality.ToString()]);
            var (width, _) = CameraQuality.FrameSize(options);
            int font = CameraQuality.FontSize(quality);
            Assert.True(width > previousWidth);
            Assert.True(font < previousFont);
            Assert.True(profiles.Add(Guid.Parse(CameraWindow.ProfileFor(quality))));
            previousWidth = width;
            previousFont = font;
        }

        Assert.Throws<UsageException>(() => CommandLine.Parse(["--camera", "--quality", "11"]));
    }

    [Fact]
    public void MonochromeCameraUsesWhiteInkAndRetainsBrailleDots()
    {
        var options = CommandLine.Parse(["--camera", "--mono", "--quality", "10", "--preset", "matrix"]);
        Assert.Equal(0xFFFFFF, options.Image.Foreground);
        Assert.Equal(0, options.Image.Background);

        var art = new AsciiArt(new PixelBuffer(2, 1, [Color.White.ToArgb(), Color.Black.ToArgb()]),
            options.Image, options.Format);
        var cell = Assert.Single(Assert.Single(art.Rows()));
        Assert.Equal("⠁", cell.Symbol);
        Assert.Equal(Color.White.ToArgb(), cell.Color.Argb);
    }

    [Fact]
    public void ResamplingInterpolatesColorAndAlpha()
    {
        var source = new PixelBuffer(2, 1, [Color.FromArgb(100, 0, 40, 100).ToArgb(), Color.FromArgb(200, 200, 80, 120).ToArgb()]);
        Assert.Equal(Color.FromArgb(150, 100, 60, 110).ToArgb(), source.Resize(1, 1)[0, 0].Argb);
    }
}
