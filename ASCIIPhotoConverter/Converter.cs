using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ASCIIPhotoConverter.Cli;
using ASCIIPhotoConverter.Export;
using ASCIIPhotoConverter.Imaging;
using ASCIIPhotoConverter.Media;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter;

internal static class Converter
{
    public static void ConvertFile(ConversionOptions options, TextWriter? progress = null)
    {
        if (options.Format != OutputFormat.Copy && !OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Для работы с изображениями требуется Windows.");

        string destination = Path.GetFullPath(options.OutputPath);
        string temp = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        try
        {
            if (options.Kind == InputKind.Media && OperatingSystem.IsWindows())
                MediaConverter.WriteAnimation(options, temp, progress);
            else
            {
                using var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write);
                if (options.Format == OutputFormat.Copy)
                {
                    using var input = File.OpenRead(options.InputPath);
                    input.CopyTo(output);
                }
                else if (OperatingSystem.IsWindows())
                    WriteImage(output, options);
            }
            File.Move(temp, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    public static int ConvertFolder(ConversionOptions options, TextWriter output, TextWriter error)
    {
        var photos = Directory.EnumerateFiles(options.InputPath).Where(CommandLine.IsPhoto)
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray();
        if (photos.Length == 0)
            throw new InvalidDataException("В папке нет поддерживаемых фотографий.");
        Directory.CreateDirectory(options.OutputPath);

        var failures = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = options.Image.Jobs };
        Parallel.ForEach(photos, parallel, photo =>
        {
            string name = CommandLine.DefaultPath(Path.GetFileName(photo), options.Format, keepInputExtension: true);
            string destination = Path.Combine(options.OutputPath, name);
            try
            {
                ConvertFile(options with
                {
                    Kind = InputKind.Still,
                    InputPath = photo,
                    OutputPath = destination,
                    Image = options.Image with { Jobs = 1 }
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or
                InvalidDataException or ExternalException or NotSupportedException or OverflowException or OutOfMemoryException)
            {
                failures[photo] = ex.Message;
            }
        });

        foreach (string photo in photos.Where(failures.ContainsKey))
            error.WriteLine($"{photo} — {failures[photo]}");
        output.WriteLine($"Преобразовано {photos.Length - failures.Count} из {photos.Length}. Папка результатов — {options.OutputPath}");
        return failures.Count == 0 ? 0 : 1;
    }

    [SupportedOSPlatform("windows")]
    private static void WriteImage(Stream output, ConversionOptions options)
    {
        if (options.Format == OutputFormat.TextImage)
        {
            using var input = File.OpenRead(options.InputPath);
            PngExporter.WriteText(input, output);
            return;
        }

        PixelBuffer pixels;
        if (options.Image.Gpu)
            pixels = MediaConverter.LoadStill(options);
        else
        {
            using var input = File.OpenRead(options.InputPath);
            pixels = PixelBuffer.Load(input, options.Image);
        }
        pixels.ApplyFilters(options.Image);

        var art = new AsciiArt(pixels, options.Image, options.Format);
        switch (options.Format)
        {
            case OutputFormat.Portrait:
                PngExporter.WritePortrait(art, output);
                break;
            case OutputFormat.Svg:
                SvgExporter.Write(art, output);
                break;
            case OutputFormat.Ansi:
                using (var writer = new StreamWriter(output, leaveOpen: true))
                    AnsiExporter.Write(art, writer);
                break;
            default:
                TextExporter.Write(art, output, options.Format);
                break;
        }
    }
}
