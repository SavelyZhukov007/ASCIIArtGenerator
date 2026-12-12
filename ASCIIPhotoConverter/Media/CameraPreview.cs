using System.Buffers;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Threading.Channels;
using ASCIIPhotoConverter.Export;
using ASCIIPhotoConverter.Imaging;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Media;

[SupportedOSPlatform("windows")]
internal static class CameraPreview
{
    public static async Task Run(ConversionOptions options, TextWriter output,
        Func<(int Width, int Height)> terminalSize, CancellationToken cancellation)
    {
        if (options.InputPath.Length == 0)
            options = options with { InputPath = MediaConverter.GetCameras().FirstOrDefault() ??
                throw new InvalidDataException("DirectShow не обнаружил веб-камеру.") };

        // Держим один кадр в очереди. Чтение камеры не ждёт терминал.
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var pool = ArrayPool<int>.Shared;
        var frames = Channel.CreateBounded<PixelBuffer>(new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.DropOldest
        }, dropped => dropped.ReturnTo(pool));

        var terminal = new TerminalPreview(output);
        double cellAspect = string.Equals(Environment.GetEnvironmentVariable("WT_PROFILE_ID"),
            Cli.CameraWindow.ProfileFor(options.Quality), StringComparison.OrdinalIgnoreCase) ? 5.0 / 9 : 0.5;
        output.Write("\u001b[?1049h\u001b[?25l");
        output.Flush();
        var producer = Task.Run(() =>
        {
            try
            {
                foreach (var frame in MediaConverter.ReadCameraFrames(options, pool, lifetime.Token))
                    if (!frames.Writer.TryWrite(frame))
                        frame.ReturnTo(pool);
                frames.Writer.TryComplete();
            }
            catch (Exception ex)
            {
                frames.Writer.TryComplete(ex);
            }
        });

        PixelBuffer? frame = null;
        int[]? scratch = null;
        try
        {
            var clock = Stopwatch.StartNew();
            double interval = TimeSpan.TicksPerSecond / (double)options.Fps;
            (int Width, int Height) lastSize = default;
            while (!cancellation.IsCancellationRequested)
            {
                // После долгой отрисовки пропускаем прошедшие такты, не отправляем их вдогонку.
                long now = clock.Elapsed.Ticks;
                long deadline = (long)((Math.Floor(now / interval) + 1) * interval);
                await Task.Delay(TimeSpan.FromTicks(Math.Max(1, deadline - now)), cancellation).ConfigureAwait(false);
                bool fresh = frames.Reader.TryRead(out var latest);
                if (fresh)
                {
                    frame?.ReturnTo(pool);
                    frame = latest;
                }
                else if (frames.Reader.Completion.IsCompleted)
                {
                    await frames.Reader.Completion.ConfigureAwait(false);
                    if (frame is null)
                        throw new InvalidDataException("Камера не вернула кадров.");
                    break;
                }

                if (frame is null)
                    continue;
                var size = terminalSize();
                if (size != lastSize || fresh)
                {
                    var (width, height) = Fit(frame.Width, frame.Height, size.Width, size.Height, options.Image, cellAspect);
                    int length = checked(width * height);
                    if (scratch is null || scratch.Length < length)
                        scratch = new int[length];
                    var pixels = frame.Resize(width, height, scratch, options.Image.Jobs);
                    pixels.ApplyFilters(options.Image);
                    terminal.Draw(new AsciiArt(pixels, options.Image, options.Format), size);
                    lastSize = size;
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            lifetime.Cancel();
            output.Write(TerminalPreview.EndUpdate + "\u001b[0m\u001b[?25h\u001b[?1049l");
            output.Flush();
            await producer.ConfigureAwait(false);
            frame?.ReturnTo(pool);
            if (frames.Reader.TryRead(out var pending))
                pending.ReturnTo(pool);
        }
    }

    internal static (int Width, int Height) Fit(int width, int height, int columns, int rows, ImageOptions image, double cellAspect = 0.5)
    {
        (int cellWidth, int cellHeight) = image.Mode switch
        {
            RenderMode.Braille => (2, 4),
            RenderMode.Advanced => (PatternMatcher.Size, PatternMatcher.Size),
            _ => (1, 1)
        };
        int availableHeight = Math.Max(1, (int)Math.Round(height * cellAspect * cellHeight / cellWidth));
        double scale = Math.Min((double)columns * cellWidth / width, (double)rows * cellHeight / availableHeight);
        if (image.Scale > 1)
            scale = Math.Min(scale, 1.0 / image.Scale);
        return (Math.Max(1, (int)Math.Floor(width * scale)),
            Math.Max(1, (int)Math.Floor(availableHeight * scale)));
    }
}
