using System.Buffers;
using System.Runtime.Versioning;
using System.Text.Json;
using ASCIIPhotoConverter.Export;
using ASCIIPhotoConverter.Imaging;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Media;

[SupportedOSPlatform("windows")]
internal static class MediaConverter
{
    public static PixelBuffer LoadStill(ConversionOptions options) =>
        ReadFrames(options, singleFrame: true, CancellationToken.None).FirstOrDefault() ??
        throw new InvalidDataException("FFmpeg не вернул изображение.");

    public static void WriteAnimation(ConversionOptions options, string destination)
    {
        var parameters = new List<string>
        {
            "-hide_banner", "-loglevel", "error", "-y", "-f", "image2pipe", "-framerate", $"{options.Fps}",
            "-c:v", "png", "-i", "pipe:0"
        };
        if (options.Format == OutputFormat.Gif)
        {
            parameters.AddRange([
                "-filter_complex_threads", "1",
                "-filter_complex", "split[palette_input][frames];[palette_input]palettegen=stats_mode=single[palette];[frames][palette]paletteuse=new=1",
                "-loop", "0", "-f", "gif"]);
        }
        else
        {
            parameters.AddRange([
                "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                "-movflags", "+faststart", "-f", "mp4"]);
        }
        parameters.Add(destination);

        using var encoder = FfmpegProcess.Start("ffmpeg", parameters, pipeInput: true);
        bool hasFrames = false;
        foreach (var pixels in ReadFrames(options, singleFrame: false, CancellationToken.None))
        {
            try
            {
                var art = Render(pixels, options);
                PngExporter.WritePortrait(art, encoder.Input, fontSize: 16, background: 0);
                hasFrames = true;
            }
            catch (IOException)
            {
                encoder.CompleteIfExited();
                throw;
            }
        }
        if (!hasFrames)
            throw new InvalidDataException("Во входном файле нет кадров.");

        encoder.Input.Dispose();
        encoder.Complete();
    }

    public static string ListCameras()
    {
        var names = GetCameras();
        return names.Length == 0 ? "DirectShow не обнаружил веб-камеру." :
            string.Join(Environment.NewLine, names.Select(name => $"\"{name}\""));
    }

    public static string[] GetCameras()
    {
        // DirectShow печатает список в stderr и завершает команду с фиктивным входом.
        using var process = FfmpegProcess.Start("ffmpeg",
            ["-hide_banner", "-nostdin", "-list_devices", "true", "-f", "dshow", "-i", "dummy"]);
        string diagnostics = process.Complete(allowFailure: true);
        if (diagnostics.Contains("Unrecognized option", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Требуется актуальная сборка FFmpeg. {diagnostics}");
        return diagnostics.Split('\n').Select(line => line.TrimEnd())
            .Where(line => line.EndsWith(" (video)", StringComparison.Ordinal))
            .Select(line => line[(line.IndexOf(']') + 1)..^8].Trim().Trim('"'))
            .Where(name => name.Length > 0).ToArray();
    }

    private static AsciiArt Render(PixelBuffer pixels, ConversionOptions options)
    {
        pixels.ApplyFilters(options.Image);
        return new AsciiArt(pixels, options.Image, options.Format);
    }

    internal static IEnumerable<PixelBuffer> ReadCameraFrames(ConversionOptions options, ArrayPool<int> pool,
        CancellationToken cancellation)
    {
        using (var preferred = ReadFrames(options, false, cancellation, pool, requestCameraSize: true).GetEnumerator())
        {
            bool started;
            try
            {
                started = preferred.MoveNext();
            }
            catch (InvalidDataException)
            {
                // DirectShow может отклонить размер, который отсутствует среди режимов камеры.
                started = false;
            }
            if (started)
            {
                do
                    yield return preferred.Current;
                while (preferred.MoveNext());
                yield break;
            }
        }

        foreach (var frame in ReadFrames(options, false, cancellation, pool))
            yield return frame;
    }

    private static IEnumerable<PixelBuffer> ReadFrames(ConversionOptions options, bool singleFrame,
        CancellationToken cancellation, ArrayPool<int>? pool = null, bool requestCameraSize = false)
    {
        bool camera = options.Kind == InputKind.Camera;
        var (sourceWidth, sourceHeight) = camera ? (options.CameraWidth, options.CameraHeight) : ProbeSize(options.InputPath);
        var (width, height) = camera ? CameraQuality.FrameSize(options) : PixelBuffer.ScaledSize(sourceWidth, sourceHeight, options.Image);
        var frame = new byte[checked(width * height * 4)];
        var parameters = new List<string> { "-hide_banner", "-loglevel", "error", "-nostdin", "-filter_threads", "1" };
        if (options.Image.Gpu)
            parameters.AddRange(["-init_hw_device", "vulkan=ascii", "-filter_hw_device", "ascii"]);

        if (camera)
        {
            int bufferSize = Math.Max(8 * 1024 * 1024, checked(sourceWidth * sourceHeight * 4));
            parameters.AddRange(["-f", "dshow", "-rtbufsize", $"{bufferSize}"]);
            if (requestCameraSize)
                parameters.AddRange(["-video_size", $"{sourceWidth}x{sourceHeight}", "-framerate", $"{options.Fps}"]);
            parameters.AddRange(["-i", $"video={options.InputPath}"]);
        }
        else
            parameters.AddRange(["-i", Path.GetFullPath(options.InputPath)]);

        string filter = singleFrame || camera ? "" : $"fps={options.Fps}:round=up,";
        filter += options.Image.Gpu
            ? $"format=bgra,hwupload,scale_vulkan=w={width}:h={height},hwdownload,format=bgra"
            : camera
                ? $"format=bgra,scale={width}:{height}:flags=bicubic:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2"
                : $"scale={width}:{height}:flags=bicubic,format=bgra";
        parameters.AddRange(["-map", "0:v:0", "-vf", filter, "-an", "-sn", "-dn"]);
        if (camera)
            parameters.AddRange(["-fps_mode", "passthrough"]);
        if (singleFrame)
            parameters.AddRange(["-frames:v", "1"]);
        parameters.AddRange(["-c:v", "rawvideo", "-threads", "1", "-f", "rawvideo", "pipe:1"]);

        using var decoder = FfmpegProcess.Start("ffmpeg", parameters);
        using var onCancel = cancellation.Register(decoder.Stop);
        while (true)
        {
            int read = decoder.Output.ReadAtLeast(frame, frame.Length, false);
            cancellation.ThrowIfCancellationRequested();
            if (read == 0)
                break;
            if (read != frame.Length)
            {
                decoder.Complete();
                throw new InvalidDataException("FFmpeg вернул неполный кадр.");
            }
            var pixels = PixelBuffer.FromBgra(width, height, frame, pool?.Rent(frame.Length / 4));
            if (singleFrame)
                decoder.Complete();
            yield return pixels;
            if (singleFrame)
                yield break;
        }
        decoder.Complete();
    }

    private static (int Width, int Height) ProbeSize(string path)
    {
        using var probe = FfmpegProcess.Start("ffprobe",
            ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height:stream_side_data=rotation",
                "-of", "json", Path.GetFullPath(path)]);
        using var buffer = new MemoryStream();
        probe.Output.CopyTo(buffer);
        probe.Complete();
        try
        {
            using var json = JsonDocument.Parse(buffer.ToArray());
            if (!json.RootElement.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0)
                throw new InvalidDataException("Во входном файле отсутствует видеопоток.");
            var stream = streams[0];
            int width = stream.GetProperty("width").GetInt32(), height = stream.GetProperty("height").GetInt32();
            if (width <= 0 || height <= 0)
                throw new InvalidDataException("Не удалось определить размер кадра.");
            if (stream.TryGetProperty("side_data_list", out var sideData) && sideData.EnumerateArray().Any(item =>
                item.TryGetProperty("rotation", out var rotation) && Math.Abs(rotation.GetDouble() % 180) == 90))
                return (height, width);
            return (width, height);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("FFprobe вернул некорректные данные о размере кадра.", ex);
        }
    }
}
