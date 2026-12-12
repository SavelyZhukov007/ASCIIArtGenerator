using System.Buffers;
using System.Globalization;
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

    public static void WriteAnimation(ConversionOptions options, string destination, TextWriter? progressOutput)
    {
        progressOutput?.WriteLine("Экспорт запущен. Читаю параметры исходника…");
        progressOutput?.Flush();
        var video = Probe(options.InputPath);
        int fps = options.FpsExplicit || video.Fps <= 0 ? options.Fps : (int)Math.Clamp(Math.Round(video.Fps), 1, 60);
        options = options with
        {
            Fps = fps,
            Image = options.Image with { Jobs = Math.Min(options.Image.Jobs, Environment.ProcessorCount) }
        };

        using var progress = new ConversionProgress(progressOutput, video.EstimatedEnd * fps);
        using var frames = ReadFrames(options, singleFrame: false, CancellationToken.None, video: video).GetEnumerator();
        if (!frames.MoveNext())
            throw new InvalidDataException("Во входном файле нет кадров.");

        var art = Render(frames.Current, options);
        using var rasterizer = new AnimationRasterizer(art);
        using var encoder = FfmpegProcess.Start("ffmpeg", EncoderArguments(options, video, rasterizer, destination), pipeInput: true);
        do
        {
            try
            {
                rasterizer.Write(art, encoder.Input);
                progress.FrameWritten();
            }
            catch (IOException)
            {
                encoder.CompleteIfExited();
                throw;
            }

            if (!frames.MoveNext())
                break;
            art = Render(frames.Current, options);
        }
        while (true);

        progress.Finalizing();
        encoder.Input.Dispose();
        encoder.Complete();
        progress.Complete();
    }

    private static List<string> EncoderArguments(ConversionOptions options, VideoInfo video, AnimationRasterizer rasterizer, string destination)
    {
        var parameters = new List<string>
        {
            "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pixel_format", "bgra",
            "-video_size", $"{rasterizer.Width}x{rasterizer.Height}", "-framerate", $"{options.Fps}", "-i", "pipe:0"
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
            (string preset, string crf) = options.Speed switch
            {
                EncodingSpeed.Fast => options.Quick ? ("ultrafast", "18") : ("veryfast", "21"),
                EncodingSpeed.Quality => ("slow", "16"),
                _ => ("medium", "18")
            };
            // Оба входа нормализуются FFmpeg относительно начала исходного контейнера.
            parameters.AddRange([
                "-i", Path.GetFullPath(options.InputPath), "-map", "0:v:0", "-map", "1:a?",
                "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2",
                "-c:v", "libx264", "-preset", preset, "-crf", crf, "-pix_fmt", "yuv420p",
                "-c:a", "copy"]);
            for (int i = 0; i < video.AudioCodecs.Length; i++)
                if (video.AudioCodecs[i] is not ("mp3" or "alac" or "ac3" or "eac3"))
                    parameters.AddRange([$"-c:a:{i}", "aac", $"-b:a:{i}", "256k",
                        $"-filter:a:{i}", "aresample=async=1:first_pts=0"]);
            parameters.AddRange(["-movflags", "+faststart", "-f", "mp4"]);
        }
        parameters.Add(destination);
        return parameters;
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
        CancellationToken cancellation, ArrayPool<int>? pool = null, bool requestCameraSize = false, VideoInfo? video = null)
    {
        bool camera = options.Kind == InputKind.Camera;
        video ??= camera ? null : Probe(options.InputPath);
        var (sourceWidth, sourceHeight) = video is null ? (options.CameraWidth, options.CameraHeight) : (video.Width, video.Height);
        var (width, height) = camera ? CameraQuality.FrameSize(options) : PixelBuffer.ScaledSize(sourceWidth, sourceHeight, options.Image);
        var frame = new byte[checked(width * height * 4)];
        int[]? animationPixels = !camera && !singleFrame ? new int[frame.Length / 4] : null;
        int filterThreads = options.Quick ? Math.Clamp(Environment.ProcessorCount / 2, 1, 16) : 1;
        var parameters = new List<string> { "-hide_banner", "-loglevel", "error", "-nostdin", "-filter_threads", $"{filterThreads}" };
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

        string filter = options.Image.Gpu
            ? $"format=bgra,hwupload,scale_vulkan=w={width}:h={height},hwdownload,format=bgra"
            : camera
                ? $"format=bgra,scale={width}:{height}:flags=bicubic:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2"
                : $"scale={width}:{height}:flags=bicubic,format=bgra";
        if (!singleFrame && video is not null)
            filter += FrameTiming(options, video);
        parameters.AddRange(["-map", "0:v:0", "-vf", filter, "-an", "-sn", "-dn"]);
        if (!singleFrame)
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
            var pixels = PixelBuffer.FromBgra(width, height, frame, animationPixels ?? pool?.Rent(frame.Length / 4));
            if (singleFrame)
                decoder.Complete();
            yield return pixels;
            if (singleFrame)
                yield break;
        }
        decoder.Complete();
    }

    private static string FrameTiming(ConversionOptions options, VideoInfo video)
    {
        bool increase = video.Fps > 0 && options.Fps - video.Fps > 0.1;
        bool motion = options.Interpolation == FrameInterpolation.Motion ||
            (options.Interpolation == FrameInterpolation.Auto && increase && !options.Quick);
        bool blend = options.Interpolation == FrameInterpolation.Auto && increase && options.Quick;
        // minterpolate требует соседние кадры и иначе теряет хвост. Добавляем запас и обрезаем по исходной шкале.
        double end = video.End > 0 ? video.End : motion ? video.EstimatedEnd : 0;
        string timing = end > 0 || motion ? ",tpad=stop_mode=clone:stop_duration=0.25" : "";
        if (motion)
            timing += $",format=yuv444p,minterpolate=fps={options.Fps}:mi_mode=mci";
        if (blend)
            timing += $",format=yuv444p,framerate=fps={options.Fps}";
        timing += $",fps={options.Fps}:start_time=0:round=near:eof_action=pass";
        if (end > 0)
            timing += ",trim=end=" + end.ToString("0.#########", CultureInfo.InvariantCulture);
        return timing + ",format=bgra";
    }

    private sealed record VideoInfo(int Width, int Height, double Fps, double End, double EstimatedEnd, string[] AudioCodecs);

    private static VideoInfo Probe(string path)
    {
        using var probe = FfmpegProcess.Start("ffprobe",
            ["-v", "error", "-show_entries", "stream=codec_type,codec_name,width,height,avg_frame_rate,r_frame_rate,start_time,duration:stream_side_data=rotation:format=start_time,duration",
                "-of", "json", Path.GetFullPath(path)]);
        using var buffer = new MemoryStream();
        probe.Output.CopyTo(buffer);
        probe.Complete();
        try
        {
            using var json = JsonDocument.Parse(buffer.ToArray());
            if (!json.RootElement.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0)
                throw new InvalidDataException("Во входном файле отсутствует видеопоток.");
            var stream = streams.EnumerateArray().FirstOrDefault(item => item.GetProperty("codec_type").GetString() == "video");
            if (stream.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("Во входном файле отсутствует видеопоток.");
            var codecs = streams.EnumerateArray().Where(item => item.GetProperty("codec_type").GetString() == "audio")
                .Select(item => item.TryGetProperty("codec_name", out var name) ? name.GetString() ?? "" : "").ToArray();
            int width = stream.GetProperty("width").GetInt32(), height = stream.GetProperty("height").GetInt32();
            if (width <= 0 || height <= 0)
                throw new InvalidDataException("Не удалось определить размер кадра.");
            if (stream.TryGetProperty("side_data_list", out var sideData) && sideData.EnumerateArray().Any(item =>
                item.TryGetProperty("rotation", out var rotation) && Math.Abs(rotation.GetDouble() % 180) == 90))
                (width, height) = (height, width);

            json.RootElement.TryGetProperty("format", out var format);
            double offset = Math.Max(0, ReadNumber(stream, "start_time") - ReadNumber(format, "start_time"));
            double duration = ReadNumber(stream, "duration");
            double end = duration > 0 ? offset + duration : 0;
            double fps = ReadRate(stream, "avg_frame_rate");
            if (fps <= 0)
                fps = ReadRate(stream, "r_frame_rate");
            return new VideoInfo(width, height, fps, end, end > 0 ? end : ReadNumber(format, "duration"), codecs);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("FFprobe вернул некорректные данные о размере кадра.", ex);
        }
    }

    private static double ReadNumber(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) &&
        double.TryParse(value.ToString(), CultureInfo.InvariantCulture, out double result) && double.IsFinite(result) ? result : 0;

    private static double ReadRate(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
            return 0;
        string[] parts = value.ToString().Split('/');
        return parts.Length == 2 && int.TryParse(parts[0], out int top) && int.TryParse(parts[1], out int bottom) && bottom > 0
            ? (double)top / bottom : 0;
    }
}
