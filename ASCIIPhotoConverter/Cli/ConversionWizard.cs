using ASCIIPhotoConverter.Media;

namespace ASCIIPhotoConverter.Cli;

internal sealed class ConversionWizard(TextReader input, TextWriter output, Func<string[]>? cameras = null)
{
    private static readonly string[] Sources = ["Изображение", "Камера", "Видео или GIF", "Папка фотографий", "Текстовый файл"];
    private static readonly string[] RenderModes =
        ["Обычный (standard)", "Braille · больше деталей", "Флойд — Стейнберг", "Байер", "Сопоставление узоров", "Расширенный Unicode"];
    private static readonly string[] RenderFlags = ["standard", "braille", "floyd-steinberg", "bayer", "advanced", "super"];

    public ConversionOptions? Read()
    {
        try
        {
            Show("Выберите источник", Sources);
            while (true)
            {
                string choice = Prompt("Номер источника, Enter — выход").Trim();
                if (choice.Length == 0)
                    return null;
                if (int.TryParse(choice, out int source) && source >= 1 && source <= Sources.Length)
                    return Configure(source);
                string path = choice.Trim('"');
                if (File.Exists(path) || Directory.Exists(path) || path.StartsWith("--camera", StringComparison.OrdinalIgnoreCase))
                    return Interactive.ReadManual(input, output, path);
                output.WriteLine($"Введите номер от 1 до {Sources.Length}.");
            }
        }
        catch (EndOfStreamException)
        {
            return null;
        }
    }

    private ConversionOptions? Configure(int source)
    {
        bool camera = source == 2, media = source == 3, batch = source == 4, text = source == 5;
        var args = new List<string>();
        string path = "";
        if (camera)
        {
            args.Add("--camera");
            string[] devices = cameras?.Invoke() ?? (OperatingSystem.IsWindows() ? MediaConverter.GetCameras() : []);
            if (devices.Length == 0)
            {
                output.WriteLine("Видеокамеры DirectShow не найдены.");
                return null;
            }
            args.Add(devices[Choose("Выберите камеру", devices, defaultIndex: 0)]);
        }
        else
        {
            path = ReadSourcePath(source);
            if (batch)
                args.Add("--batch");
            args.Add(path);
        }

        if (camera)
            output.WriteLine("Вывод камеры — цветной ANSI в отдельном полноэкранном окне.");
        else if (media)
        {
            int defaultFormat = Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            args.Add(Choose("Формат результата", ["MP4", "Анимированный GIF"], defaultFormat) == 0 ? "--video" : "--gif");
        }
        else if (text)
        {
            if (Choose("Формат результата", ["TXT · копия файла", "PNG · изображение текста"], 0) == 1)
                args.Add("-j");
        }
        else
        {
            string[] flags = ["", "--ansi", "-h", "--svg", "-u", "-c"];
            int choice = Choose("Формат результата", ["TXT", "Цветной ANSI", "HTML", "SVG", "PNG-портрет", "HTML-фрагмент в TXT"], 0);
            if (choice != 0)
                args.Add(flags[choice]);
        }

        if (!text)
        {
            int mode = Choose("Способ преобразования", RenderModes, camera ? 1 : 0);
            args.AddRange(["-d", RenderFlags[mode]]);
            if (camera)
                args.AddRange(["--fps", ReadNumber("Лимит FPS предпросмотра", 1, 60, 30)]);
            if (media)
            {
                string fps = ReadNumber("Частота кадров результата", 1, 60, 0, "как у источника");
                if (fps != "0")
                    args.AddRange(["--fps", fps]);
            }
            if (Choose("Настройки изображения", ["По умолчанию", "Настроить"], 0) == 1)
            {
                ReadImageSettings(args, mode, camera, batch);
                if (media && Choose("Режим обработки видео", ["Сбалансированный", "Быстрый · задействовать доступные потоки"], 0) == 1)
                    args.Add("--quick");
            }
        }

        var defaults = CommandLine.Parse(args.ToArray());
        if (camera)
        {
            output.WriteLine("Для остановки камеры нажмите Ctrl+C.");
            return defaults;
        }

        while (true)
        {
            string destination = Prompt(batch ? $"Папка результата [{defaults.OutputPath}]" :
                $"Файл результата [{defaults.OutputPath}]").Trim().Trim('"');
            if (destination.Length == 0)
                return defaults;
            try
            {
                return CommandLine.Parse([..args, "-o", destination]);
            }
            catch (Exception ex) when (ex is UsageException or ArgumentException or NotSupportedException)
            {
                output.WriteLine(ex.Message);
            }
        }
    }

    private void ReadImageSettings(List<string> args, int mode, bool camera, bool batch)
    {
        string[] styles = ["Без пресета", "Matrix", "Retro", "Cyberpunk", "Minimal"];
        int style = Choose("Стиль", styles, 0);
        if (style != 0)
            args.AddRange(["--preset", styles[style]]);

        if (mode != 1)
        {
            int palette = Choose("Палитра", ["Готовая", "Подбор по плотности символов шрифта", "Свои символы"], 0);
            if (palette == 1)
                args.AddRange(["--auto-palette", "--font", ReadFont()]);
            if (palette == 2)
            {
                while (true)
                {
                    string symbols = Prompt("Символы от светлого к тёмному. Пробелы сохраняются");
                    if (symbols.Length > 0 && !symbols.Any(char.IsControl))
                    {
                        args.AddRange(["-p", symbols]);
                        break;
                    }
                    output.WriteLine("Введите хотя бы один символ без управляющих знаков.");
                }
            }
        }
        args.AddRange(["-s", ReadNumber("Масштаб. Чем меньше число, тем больше деталей", 1, int.MaxValue, camera ? 1 : 4),
            "-b", ReadNumber("Яркость", -100, 100, camera ? 8 : 0),
            "-k", ReadNumber("Контраст", -100, 100, 0)]);
        if (Choose("Инвертировать цвета", ["Нет", "Да"], 0) == 1)
            args.Add("-i");
        if (Choose("Повысить резкость", ["Нет", "Да"], 0) == 1)
            args.Add("-q");
        if (Choose("Масштабирование", ["CPU", "GPU · Vulkan и FFmpeg"], 0) == 1)
            args.Add("--gpu");
        args.AddRange(["--jobs", ReadNumber(batch ? "Параллельных файлов" : "Потоков обработки", 1, 256,
            camera ? CameraQuality.DefaultJobs : 1)]);
        if (camera)
        {
            string width = ReadNumber("Ширина сетки до подгонки под терминал", 1, 4096, 1920);
            string height = ReadNumber("Высота сетки до подгонки под терминал", 1, 4096, 1080);
            args.AddRange(["--camera-size", $"{width}x{height}", "--quality",
                ReadNumber("Детализация в полноэкранном окне", 1, CameraQuality.Maximum, CameraQuality.Maximum)]);
            if (Choose("Цвет предпросмотра", ["Цветной", "Чёрно-белый"], 0) == 1)
                args.Add("--mono");
        }
    }

    private string ReadFont()
    {
        while (true)
        {
            string font = Prompt("Имя шрифта [Courier New]").Trim();
            if (!font.Any(char.IsControl))
                return font.Length == 0 ? "Courier New" : font;
            output.WriteLine("Введите имя шрифта без управляющих знаков.");
        }
    }

    private string ReadSourcePath(int source)
    {
        while (true)
        {
            string path = Prompt(source == 4 ? "Путь к папке фотографий" : "Путь к файлу").Trim().Trim('"');
            bool valid = source == 4 ? Directory.Exists(path) : File.Exists(path) && (source switch
            {
                1 => CommandLine.IsPhoto(path),
                3 => CommandLine.IsMedia(path),
                _ => Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase)
            });
            if (valid)
                return path;
            output.WriteLine($"Укажите существующий источник выбранного типа «{Sources[source - 1]}».");
        }
    }

    private int Choose(string title, string[] choices, int defaultIndex)
    {
        Show(title, choices);
        return int.Parse(ReadNumber("Номер", 1, choices.Length, defaultIndex + 1)) - 1;
    }

    private void Show(string title, string[] choices)
    {
        output.WriteLine(title);
        for (int i = 0; i < choices.Length; i++)
            output.WriteLine($"  {i + 1}. {choices[i]}");
    }

    private string ReadNumber(string label, int min, int max, int fallback, string? defaultLabel = null)
    {
        while (true)
        {
            string value = Prompt($"{label} [{defaultLabel ?? fallback.ToString()}]").Trim();
            if (value.Length == 0)
                return fallback.ToString();
            if (int.TryParse(value, out int number) && number >= min && number <= max)
                return number.ToString();
            output.WriteLine($"Введите число от {min} до {max}.");
        }
    }

    private string Prompt(string label)
    {
        output.Write($"{label}> ");
        output.Flush();
        return input.ReadLine() ?? throw new EndOfStreamException();
    }
}
