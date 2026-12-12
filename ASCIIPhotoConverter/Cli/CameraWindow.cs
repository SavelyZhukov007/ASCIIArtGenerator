using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using ASCIIPhotoConverter.Media;

namespace ASCIIPhotoConverter.Cli;

[SupportedOSPlatform("windows")]
internal static class CameraWindow
{
    internal const string ProfileId = "{416d7a06-86c6-40d1-8835-d9610769c995}";

    internal static string ProfileFor(int quality) => quality == CameraQuality.Maximum ? ProfileId :
        $"{{416d7a06-86c6-40d1-8835-d9610769c8{quality:D2}}}";

    public static void Open(ConversionOptions options)
    {
        string host = Environment.ProcessPath ?? throw new IOException("Не удалось определить путь к программе.");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string terminal = Path.Combine(local, "Microsoft", "Windows Terminal");
        RegisterProfile(terminal);

        string alias = Path.Combine(local, "Microsoft", "WindowsApps", "wt.exe");
        var info = new ProcessStartInfo(File.Exists(alias) ? alias : "wt.exe") { UseShellExecute = false };
        foreach (string arg in Arguments(options, host, typeof(Program).Assembly.Location, Directory.GetCurrentDirectory()))
            info.ArgumentList.Add(arg);

        try
        {
            using var process = Process.Start(info) ?? throw new IOException("Не удалось открыть окно камеры.");
            if (process.WaitForExit(1000) && process.ExitCode != 0)
                throw new IOException($"Windows Terminal завершил запуск с кодом {process.ExitCode}. Проверьте профиль ASCII Camera.");
        }
        catch (Win32Exception ex)
        {
            throw new IOException("Для отдельного окна установите Windows Terminal. Для текущего окна используйте --in-terminal.", ex);
        }
    }

    internal static IEnumerable<string> Arguments(ConversionOptions options, string host, string assembly, string directory)
    {
        var args = new List<string>
        {
            "-w", "new", "--fullscreen", "new-tab", "--profile", ProfileFor(options.Quality),
            "--startingDirectory", directory, host
        };
        if (Path.GetFileName(host).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            args.Add(assembly);
        args.AddRange(["--camera-session", Encode(options)]);
        return args;
    }

    internal static string Encode(ConversionOptions options) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(options with { InTerminal = true }));

    internal static ConversionOptions Decode(string session)
    {
        try
        {
            var options = JsonSerializer.Deserialize<ConversionOptions>(Convert.FromBase64String(session));
            if (options is not { Kind: InputKind.Camera, Format: OutputFormat.Ansi, InTerminal: true } ||
                options.Fps is < 1 or > 60 || options.CameraWidth is < 1 or > 4096 ||
                options.CameraHeight is < 1 or > 4096 || options.Image is null || options.InputPath is null ||
                options.Image.Scale < 1 || options.Image.Jobs is < 1 or > 256 ||
                options.Quality is < 1 or > CameraQuality.Maximum)
                throw new UsageException("Некорректные параметры окна камеры. Запустите --camera.");
            return options;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            throw new UsageException("Некорректные параметры окна камеры. Запустите --camera.");
        }
    }

    private static void RegisterProfile(string terminal)
    {
        string directory = Path.Combine(terminal, "Fragments", "ASCIIPhotoConverter");
        string path = Path.Combine(directory, "camera.json");
        string profile = JsonSerializer.Serialize(new
        {
            profiles = Enumerable.Range(1, CameraQuality.Maximum).Reverse().Select(quality =>
                new
                {
                    guid = ProfileFor(quality),
                    name = quality == CameraQuality.Maximum ? "ASCII Camera" : $"ASCII Camera {quality}/10",
                    font = new { face = "Cascadia Mono", size = CameraQuality.FontSize(quality) },
                    padding = "0",
                    scrollbarState = "hidden",
                    background = "#000000",
                    opacity = 100,
                    useAcrylic = false,
                    closeOnExit = "graceful"
                }).ToArray()
        });
        if (File.Exists(path) && File.ReadAllText(path) == profile)
            return;

        Directory.CreateDirectory(directory);
        string temp = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            File.WriteAllText(temp, profile);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }

        // Settings watcher перечитывает фрагменты при изменении времени основного файла.
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string packages = Path.Combine(local, "Packages");
        string[] settingsFiles =
        [
            Path.Combine(terminal, "settings.json"),
            Path.Combine(packages, "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "LocalState", "settings.json"),
            Path.Combine(packages, "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe", "LocalState", "settings.json")
        ];
        foreach (string settings in settingsFiles)
            if (File.Exists(settings))
                File.SetLastWriteTimeUtc(settings, DateTime.UtcNow);
        // Notification comes from the filesystem and is debounced by Terminal.
        if (settingsFiles.Any(File.Exists))
            Thread.Sleep(500);
    }
}
