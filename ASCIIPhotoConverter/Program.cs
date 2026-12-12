using System.Runtime.InteropServices;
using System.Text;
using ASCIIPhotoConverter.Cli;
using ASCIIPhotoConverter.Media;

namespace ASCIIPhotoConverter;

internal static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (Console.IsInputRedirected)
            Console.InputEncoding = Encoding.UTF8;
        return Run(args, Console.In, Console.Out, Console.Error);
    }

    internal static int Run(string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        try
        {
            if (args is ["--help"] or ["/?"])
            {
                output.WriteLine(Interactive.Help);
                return 0;
            }

            if (args is ["--list-cameras"])
            {
                if (!OperatingSystem.IsWindows())
                    throw new PlatformNotSupportedException("Для DirectShow требуется Windows.");
                output.WriteLine(MediaConverter.ListCameras());
                return 0;
            }

            if (args is ["--camera-session", var session] && OperatingSystem.IsWindows())
                return PreviewCamera(CameraWindow.Decode(session), output);

            var options = args.Length == 0 ? Interactive.Read(input, output) : CommandLine.Parse(args);
            if (options is null)
                return 0;

            if (options.Kind == InputKind.Batch)
                return Converter.ConvertFolder(options, output, error);
            if (options.Kind == InputKind.Camera)
                return PreviewCamera(options, output);

            Converter.ConvertFile(options, output);
            output.WriteLine($"Результат сохранён в файл {options.OutputPath}");
            if (options.Format is OutputFormat.Text or OutputFormat.ColorText or OutputFormat.Ansi)
            {
                using var terminal = options.Format == OutputFormat.Ansi && OperatingSystem.IsWindows()
                    ? TerminalMode.EnableAnsi() : null;
                if (options.Format != OutputFormat.Ansi)
                    output.WriteLine("--- Результат преобразования ---");
                foreach (var line in File.ReadLines(options.OutputPath))
                    output.WriteLine(line);
                if (options.Format != OutputFormat.Ansi)
                    output.WriteLine("--- Конец ---");
            }
            return 0;
        }
        catch (UsageException ex)
        {
            error.WriteLine($"Ошибка параметров. {ex.Message} Справка по команде --help.");
            return 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            ArgumentException or InvalidDataException or ExternalException or NotSupportedException)
        {
            error.WriteLine($"Ошибка преобразования. {ex.Message}");
            return 1;
        }
        catch (Exception ex) when (ex is OverflowException or OutOfMemoryException)
        {
            error.WriteLine("Недостаточно памяти или слишком большой результат. Увеличьте значение -s.");
            return 1;
        }
    }

    private static int PreviewCamera(ConversionOptions options, TextWriter output)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Для DirectShow требуется Windows.");
        if (!options.InTerminal)
        {
            CameraWindow.Open(options);
            output.WriteLine("Камера открывается в отдельном окне Windows Terminal. Ctrl+C завершает предпросмотр.");
            return 0;
        }
        if (Console.IsOutputRedirected)
            throw new UsageException("Для предпросмотра откройте терминал с поддержкой ANSI.");

        using var terminal = TerminalMode.EnableAnsi();
        // Console.Out сбрасывает маленький буфер при каждой записи. Для кадров нужен один сброс в конце.
        using var bufferedOutput = ReferenceEquals(output, Console.Out)
            ? new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false), 16 * 1024, leaveOpen: true)
            : null;
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, args) =>
        {
            args.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += handler;
        try
        {
            CameraPreview.Run(options, bufferedOutput ?? output,
                () => (Math.Max(1, Console.WindowWidth - 1), Math.Max(1, Console.WindowHeight - 1)),
                cancellation.Token).GetAwaiter().GetResult();
            return 0;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }
}
