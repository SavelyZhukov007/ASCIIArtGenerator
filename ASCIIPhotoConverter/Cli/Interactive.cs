using System.Text;

namespace ASCIIPhotoConverter.Cli;

internal static class Interactive
{
    private const string ImageHelp = """
        Для изображений JPG, JPEG, PNG, BMP, TIFF и TIF
          -s N       уменьшить ширину в N раз, высоту в 2N раз (N = 4 по умолчанию)
          -p " .o#"  своя палитра от светлого к тёмному, включая пробелы
          -d режим   standard, floyd-steinberg, bayer, advanced, super или braille
          -b N       яркость от -100 до 100
          -k N       контраст от -100 до 100
          -i         инверсия цветов
          -q         повысить резкость
          -c         цветной HTML-фрагмент в TXT
          -h         HTML-страница в цвете
          -u         цветной PNG-портрет
          --braille  вывод символами Braille из участков 2×4 пикселя
          --auto-palette  упорядочить символы по плотности в выбранном шрифте
          --font ИМЯ      шрифт для анализа и графического экспорта
          --ansi     цвет RGB в терминале и файле .ansi
          --svg      векторный цветной SVG
          --jobs N   число параллельных операций (1–256)
          --gpu      масштабирование на Vulkan через FFmpeg
          --preset ИМЯ  matrix, retro, cyberpunk или minimal
        """;
    private const string TextHelp = """
        Для TXT
          -j         сохранить текст как PNG (по умолчанию текст копируется)
        """;
    private const string OutputHelp = "  -o путь    сохранить результат по указанному пути";
    private const string MediaHelp = """
        Видео и анимированные GIF используют FFmpeg и FFprobe.
          --video    создать MP4, формат по умолчанию для видео
          --gif      создать зацикленный GIF, формат по умолчанию для GIF
          --fps N    частота вывода (1–60, по умолчанию как у источника для файлов и 30 для камеры)
          --speed fast|balanced|quality  настройки кодирования MP4
          --interpolate auto|motion|duplicate  способ повышения FPS
          --quick    использовать доступные потоки и ускорить экспорт видео или GIF
          --batch ПАПКА  конвертировать фотографии в папке
          --list-cameras  показать имена камер DirectShow
          --camera [ИМЯ]  открыть камеру на весь экран, по умолчанию выбирается первая
          --camera-size ШxВ  целевой размер кадра, по умолчанию 1920x1080
          --in-terminal  показать камеру в текущем терминале
          --quality N  детализация камеры от 1 до 10 (по умолчанию 10)
          --mono      чёрно-белый предпросмотр камеры
        """;
    public const string Help = "ASCIIPhotoConverter <файл или папка> [параметры]\nБез аргументов открывается пошаговое меню.\n" +
        ImageHelp + "\n" + TextHelp + "\n" + MediaHelp + "\n" + OutputHelp;

    public static ConversionOptions? Read(TextReader input, TextWriter output) =>
        new ConversionWizard(input, output).Read();

    internal static ConversionOptions? ReadManual(TextReader input, TextWriter output, string path)
    {
        bool camera = path.Equals("--camera", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("--camera ", StringComparison.OrdinalIgnoreCase);
        if (!camera)
            path = path.Trim('"');
        if (!camera && !File.Exists(path) && !Directory.Exists(path))
        {
            output.WriteLine($"Файл не найден. Проверьте путь {path}");
            return null;
        }

        try
        {
            bool text = !camera && CommandLine.IsText(path);
            output.WriteLine(text ? TextHelp : ImageHelp);
            if (!text)
                output.WriteLine(MediaHelp);
            output.WriteLine(OutputHelp);
            output.WriteLine("Введите параметры. Пустая строка запускает преобразование.");
            var args = camera && path.Length > 8 ? new List<string> { "--camera", path[9..].Trim().Trim('"') } : [path];
            while (true)
            {
                output.Write("> ");
                string? line = input.ReadLine();
                if (string.IsNullOrWhiteSpace(line))
                    return CommandLine.Parse(args.ToArray());
                args.AddRange(Tokenize(line));
            }
        }
        catch (UsageException ex)
        {
            output.WriteLine(ex.Message);
            return null;
        }
    }

    private static IEnumerable<string> Tokenize(string line)
    {
        var token = new StringBuilder();
        bool quoted = false, started = false;
        foreach (char c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
                started = true;
            }
            else if (!quoted && char.IsWhiteSpace(c))
            {
                if (started)
                    yield return token.ToString();
                token.Clear();
                started = false;
            }
            else
            {
                token.Append(c);
                started = true;
            }
        }
        if (quoted)
            throw new UsageException("Закройте двойные кавычки.");
        if (started)
            yield return token.ToString();
    }
}
