using System.ComponentModel;
using System.Diagnostics;

namespace ASCIIPhotoConverter.Media;

internal sealed class FfmpegProcess : IDisposable
{
    private readonly Process process;
    private readonly Task<string> errors;
    private readonly string name;

    private FfmpegProcess(Process process, string name)
    {
        this.process = process;
        this.name = name;
        errors = process.StandardError.ReadToEndAsync();
    }

    public Stream Output => process.StandardOutput.BaseStream;
    public Stream Input => process.StandardInput.BaseStream;

    public static FfmpegProcess Start(string name, IEnumerable<string> args, bool pipeInput = false)
    {
        string executable = FindExecutable(name);
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = pipeInput,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string arg in args)
            info.ArgumentList.Add(arg);

        try
        {
            return new FfmpegProcess(Process.Start(info)!, name);
        }
        catch (Win32Exception ex)
        {
            throw new IOException($"Не удалось запустить {name}. Добавьте FFmpeg и FFprobe в PATH или задайте ASCII_FFMPEG_DIR.", ex);
        }
    }

    internal static string FindExecutable(string name)
    {
        string filename = name + ".exe";
        string? configured = Environment.GetEnvironmentVariable("ASCII_FFMPEG_DIR");
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.Combine(configured, filename);

        string adjacent = Path.Combine(AppContext.BaseDirectory, filename);
        if (File.Exists(adjacent))
            return adjacent;

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (!File.Exists(Path.Combine(directory.FullName, "ASCIIPhotoConverter.csproj")))
                continue;
            string local = Path.Combine(directory.FullName, ".tools", "ffmpeg", filename);
            if (File.Exists(local))
                return local;
            break;
        }

        return name;
    }

    public string Complete(bool allowFailure = false)
    {
        process.WaitForExit();
        string diagnostics = errors.GetAwaiter().GetResult().Trim();
        if (process.ExitCode != 0 && !allowFailure)
            throw new InvalidDataException($"{name} завершился с кодом {process.ExitCode}. {diagnostics}");
        return diagnostics;
    }

    public void CompleteIfExited()
    {
        if (process.HasExited)
            Complete();
    }

    public void Stop()
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Процесс успел завершиться.
        }
    }

    public void Dispose()
    {
        try
        {
            Stop();
        }
        finally
        {
            process.Dispose();
        }
    }
}
