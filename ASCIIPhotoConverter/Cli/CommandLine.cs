using ASCIIPhotoConverter.Media;

namespace ASCIIPhotoConverter.Cli;

internal sealed class UsageException(string message) : Exception(message);

internal static class CommandLine
{
    public static bool IsPhoto(string path) => Extension(path) is
        ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tiff" or ".tif";

    public static bool IsMedia(string path) => Extension(path) is
        ".gif" or ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".m4v" or ".wmv" or ".mpeg" or ".mpg";

    private static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();

    public static bool IsText(string path)
    {
        if (Directory.Exists(path))
            return false;
        if (Extension(path) == ".txt")
            return true;
        if (IsPhoto(path) || IsMedia(path))
            return false;
        throw new UsageException("Укажите поддерживаемое изображение, видео, GIF, TXT или папку.");
    }

    public static ConversionOptions Parse(string[] args)
    {
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
            throw new UsageException("Укажите входной файл, папку или --camera.");

        bool capture = args[0].Equals("--camera", StringComparison.OrdinalIgnoreCase);
        bool batch = args[0].Equals("--batch", StringComparison.OrdinalIgnoreCase);
        bool hasSource = args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]) && !args[1].StartsWith('-');
        if (batch && !hasSource)
            throw new UsageException("Укажите папку после --batch.");

        int firstFlag = (capture || batch) && hasSource ? 2 : 1;
        string input = capture && !hasSource ? "" : args[firstFlag - 1];
        batch |= !capture && Directory.Exists(input);
        bool text = !capture && !batch && IsText(input);
        var kind = capture ? InputKind.Camera : batch ? InputKind.Batch : IsMedia(input) ? InputKind.Media : InputKind.Still;
        string? output = null;
        var image = capture ? new ImageOptions(Scale: 1, Mode: RenderMode.Braille, Brightness: 8,
            Jobs: CameraQuality.DefaultJobs) : new ImageOptions();
        OutputFormat? selected = null;
        bool color = false, fpsSelected = false, cameraSizeSelected = false, inTerminal = false, mono = false, quick = false;
        int? quality = null;
        int fps = capture ? 30 : 15, cameraWidth = 1920, cameraHeight = 1080;
        string? preset = null;
        FrameInterpolation? interpolation = null;
        EncodingSpeed? speed = null;

        void SelectFormat(OutputFormat format)
        {
            if (selected is not null && selected != format)
                throw new UsageException("Выберите один формат вывода.");
            selected = format;
        }

        for (int i = firstFlag; i < args.Length; i++)
        {
            string flag = args[i].ToLowerInvariant();
            string Value()
            {
                if (++i >= args.Length || args[i].Length == 0)
                    throw new UsageException($"Для {flag} требуется значение.");
                return args[i];
            }

            int Number(int min, int max)
            {
                if (!int.TryParse(Value(), out int n) || n < min || n > max)
                    throw new UsageException($"Для {flag} требуется целое число от {min} до {max}.");
                return n;
            }

            if (text && flag is not ("-j" or "-o"))
                throw new UsageException($"Для TXT доступны только -j и -o. Получено {flag}.");

            switch (flag)
            {
                case "-o":
                    output = Value();
                    if (string.IsNullOrWhiteSpace(output) || output.StartsWith('-'))
                        throw new UsageException("Укажите путь после -o. Для имени с дефисом используйте относительный путь.");
                    break;
                case "-j" when text: SelectFormat(OutputFormat.TextImage); break;
                case "-s": image = image with { Scale = Number(1, int.MaxValue) }; break;
                case "-b": image = image with { Brightness = Number(-100, 100) }; break;
                case "-k": image = image with { Contrast = Number(-100, 100) }; break;
                case "-i": image = image with { Invert = true }; break;
                case "-q": image = image with { Sharpen = true }; break;
                case "-p":
                    string palette = Value();
                    if (palette.Any(char.IsControl))
                        throw new UsageException("Палитра не должна содержать управляющие символы.");
                    image = image with { Palette = palette };
                    break;
                case "-d":
                    var mode = Value().ToLowerInvariant() switch
                    {
                        "standard" => RenderMode.Standard,
                        "floyd-steinberg" => RenderMode.FloydSteinberg,
                        "bayer" => RenderMode.Bayer,
                        "advanced" => RenderMode.Advanced,
                        "super" => RenderMode.Super,
                        "braille" => RenderMode.Braille,
                        _ => throw new UsageException("Для -d выберите standard, floyd-steinberg, bayer, advanced, super или braille.")
                    };
                    image = image with { Mode = mode };
                    break;
                case "--braille": image = image with { Mode = RenderMode.Braille }; break;
                case "--auto-palette": image = image with { AutoPalette = true }; break;
                case "--font":
                    string font = Value().Trim();
                    if (font.Length == 0 || font.Any(char.IsControl))
                        throw new UsageException("Укажите название шрифта после --font.");
                    image = image with { Font = font };
                    break;
                case "--jobs": image = image with { Jobs = Number(1, 256) }; break;
                case "--gpu": image = image with { Gpu = true }; break;
                case "--quick": quick = true; break;
                case "--fps": fps = Number(1, 60); fpsSelected = true; break;
                case "--interpolate":
                    interpolation = Value().ToLowerInvariant() switch
                    {
                        "auto" => FrameInterpolation.Auto,
                        "motion" => FrameInterpolation.Motion,
                        "duplicate" => FrameInterpolation.Duplicate,
                        _ => throw new UsageException("Для --interpolate выберите auto, motion или duplicate.")
                    };
                    break;
                case "--speed":
                    speed = Value().ToLowerInvariant() switch
                    {
                        "fast" => EncodingSpeed.Fast,
                        "balanced" => EncodingSpeed.Balanced,
                        "quality" => EncodingSpeed.Quality,
                        _ => throw new UsageException("Для --speed выберите fast, balanced или quality.")
                    };
                    break;
                case "--quality": quality = Number(1, CameraQuality.Maximum); break;
                case "--mono": mono = true; break;
                case "--in-terminal": inTerminal = true; break;
                case "--camera-size":
                    string[] size = Value().Split('x', 'X');
                    if (size.Length != 2 || !int.TryParse(size[0], out cameraWidth) ||
                        !int.TryParse(size[1], out cameraHeight) || cameraWidth is < 1 or > 4096 ||
                        cameraHeight is < 1 or > 4096)
                        throw new UsageException("Для --camera-size укажите ШИРИНАxВЫСОТА, например 640x480.");
                    cameraSizeSelected = true;
                    break;
                case "--preset": preset = Value().ToLowerInvariant(); break;
                case "-c": color = true; break;
                case "-h": SelectFormat(OutputFormat.Html); break;
                case "-u": SelectFormat(OutputFormat.Portrait); break;
                case "--ansi": SelectFormat(OutputFormat.Ansi); break;
                case "--svg": SelectFormat(OutputFormat.Svg); break;
                case "--video": SelectFormat(OutputFormat.Video); break;
                case "--gif": SelectFormat(OutputFormat.Gif); break;
                default: throw new UsageException($"Недопустимый параметр {flag}.");
            }
        }

        if (image.Mode == RenderMode.Braille && (image.AutoPalette || image.Palette is not null))
            throw new UsageException("Режим Braille формирует символы из точек без палитры.");

        image = preset switch
        {
            null => image,
            "matrix" => Style(image, " .:+=x01#@", 0x33FF66, 0x061208),
            "retro" => Style(image, " .,:;ox%#@", 0xFFB05A, 0x201007),
            "cyberpunk" => Style(image, " .:+*%▓█", 0xFF54DE, 0x160D2D),
            "minimal" => Style(image, " .:o#", 0x202124, 0xFAFAFA),
            _ => throw new UsageException("Доступные пресеты: Matrix, Retro, Cyberpunk, Minimal.")
        };

        if (fpsSelected && kind is not (InputKind.Camera or InputKind.Media))
            throw new UsageException("--fps доступен для видео, GIF и веб-камеры.");
        if (!capture && (quality.HasValue || mono))
            throw new UsageException("--quality и --mono доступны для веб-камеры.");
        if (mono)
            image = image with { Foreground = 0xFFFFFF, Background = 0 };
        if (inTerminal && !capture)
            throw new UsageException("--in-terminal доступен для веб-камеры.");
        if (cameraSizeSelected && !capture)
            throw new UsageException("--camera-size доступен для веб-камеры.");

        var defaultFormat = kind switch
        {
            InputKind.Camera => OutputFormat.Ansi,
            InputKind.Media => Extension(input) == ".gif" ? OutputFormat.Gif : OutputFormat.Video,
            _ => text ? OutputFormat.Copy : color ? OutputFormat.ColorText : OutputFormat.Text
        };
        var format = selected ?? defaultFormat;
        if (capture && (format != OutputFormat.Ansi || output is not null))
            throw new UsageException("Веб-камера выводит ANSI в терминал.");
        if (quick && kind != InputKind.Media)
            throw new UsageException("--quick доступен при экспорте видео или GIF.");
        if (quick)
            image = image with { Jobs = Math.Clamp(Environment.ProcessorCount, 1, 256) };
        if (interpolation.HasValue && kind != InputKind.Media)
            throw new UsageException("--interpolate доступен при экспорте видео или GIF.");
        if (speed.HasValue && (kind != InputKind.Media || format != OutputFormat.Video))
            throw new UsageException("--speed доступен при экспорте MP4.");
        if (kind == InputKind.Media && format is not (OutputFormat.Video or OutputFormat.Gif))
            throw new UsageException("Для видео и GIF укажите --video или --gif.");
        if ((kind is InputKind.Still or InputKind.Batch) && (format is OutputFormat.Video or OutputFormat.Gif))
            throw new UsageException("--video и --gif требуют видео или анимированный GIF.");

        if (capture)
            output = "";
        else if (batch)
            output ??= Path.Combine(input, "ascii-output");
        else
            output ??= DefaultPath(input, format);

        if (!capture && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(input)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(output)), StringComparison.OrdinalIgnoreCase))
            throw new UsageException("Входной и выходной пути должны отличаться.");

        return new ConversionOptions(input, output, format, image, kind, fps, cameraWidth, cameraHeight, inTerminal, quality ?? CameraQuality.Maximum, fpsSelected,
            interpolation ?? FrameInterpolation.Auto, speed ?? (quick ? EncodingSpeed.Fast : EncodingSpeed.Balanced), quick);
    }

    private static ImageOptions Style(ImageOptions options, string palette, int foreground, int background) =>
        options with { Palette = options.Palette ?? palette, Foreground = foreground, Background = background };

    internal static string DefaultPath(string input, OutputFormat format, bool keepInputExtension = false)
    {
        string stem = keepInputExtension ? Path.GetFileName(input) : Path.GetFileNameWithoutExtension(input);
        string name = format switch
        {
            OutputFormat.Copy => $"output_{stem}.txt",
            OutputFormat.TextImage => $"text_{stem}.png",
            OutputFormat.Html => $"ascii_{stem}.html",
            OutputFormat.Portrait => $"ascii_portrait_{stem}.png",
            OutputFormat.Ansi => $"ascii_{stem}.ansi",
            OutputFormat.Svg => $"ascii_{stem}.svg",
            OutputFormat.Video => $"ascii_{stem}.mp4",
            OutputFormat.Gif => $"ascii_{stem}.gif",
            _ => $"ascii_{stem}.txt"
        };
        return Path.Combine(Path.GetDirectoryName(input) ?? "", name);
    }
}
