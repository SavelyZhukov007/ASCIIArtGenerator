using ASCIIPhotoConverter.Cli;
using Xunit;

namespace ASCIIPhotoConverter.Tests;

public class ConversionWizardTests
{
    [Fact]
    public void CameraShowsOnlyRelevantChoicesAndUsesSelectedDevice()
    {
        using var input = new StringReader("2\n2\n\n120\n24\n\n");
        using var output = new StringWriter();
        var result = new ConversionWizard(input, output, () => ["Built-in camera", "USB camera"]).Read();

        Assert.NotNull(result);
        Assert.Equal("USB camera", result.InputPath);
        Assert.Equal(InputKind.Camera, result.Kind);
        Assert.Equal(OutputFormat.Ansi, result.Format);
        Assert.Equal(RenderMode.Braille, result.Image.Mode);
        Assert.Equal(24, result.Fps);
        Assert.Contains("Введите число от 1 до 60", output.ToString());
        Assert.DoesNotContain("Файл результата", output.ToString());
    }

    [Theory]
    [InlineData(1, "input image.jpg", "4\n2\n\n", "Svg")]
    [InlineData(3, "animation.gif", "\n\n\n\n", "Gif")]
    [InlineData(5, "input text.txt", "2\n", "TextImage")]
    public void FileWizardUsesCompatibleOptions(int source, string name, string choices, string expected)
    {
        var folder = Directory.CreateTempSubdirectory("wizard ");
        try
        {
            string path = Path.Combine(folder.FullName, name);
            File.WriteAllBytes(path, []);
            using var input = new StringReader($"{source}\nwrong.input\n\"{path}\"\n{choices}\n");
            using var output = new StringWriter();
            var result = new ConversionWizard(input, output).Read();

            Assert.NotNull(result);
            Assert.Equal(path, result.InputPath);
            Assert.Equal(expected, result.Format.ToString());
            Assert.Contains("Укажите существующий источник", output.ToString());
            if (source != 3)
                Assert.DoesNotContain("Частота кадров результата", output.ToString());
            if (source == 5)
                Assert.DoesNotContain("Способ преобразования", output.ToString());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AdvancedBrailleSettingsSkipPaletteAndKeepPreset()
    {
        using var input = new StringReader("2\n\n\n\n2\n2\n\n\n\n\n\n\n\n\n\n\n\n");
        using var output = new StringWriter();
        var result = new ConversionWizard(input, output, () => ["Camera"]).Read();

        Assert.NotNull(result);
        Assert.Equal(RenderMode.Braille, result.Image.Mode);
        Assert.Equal(0x33FF66, result.Image.Foreground);
        Assert.DoesNotContain("Подбор по плотности", output.ToString());
    }
}
