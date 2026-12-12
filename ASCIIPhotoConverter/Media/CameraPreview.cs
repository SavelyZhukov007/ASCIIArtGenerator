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
        var frames = Channel.CreateBounded<PixelBuffer>(new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.DropOldest
        });
        double ratio = Math.Min(1, 960.0 / Math.Max(options.CameraWidth, options.CameraHeight));
        var capture = options with
        {
            CameraWidth = Math.Max(1, (int)Math.Round(options.CameraWidth * ratio)),
            CameraHeight = Math.Max(1, (int)Math.Round(options.CameraHeight * ratio)),
            Image = options.Image with { Scale = 1 }
        };

        var terminal = new TerminalPreview(output);
        output.Write("\u001b[?1049h\u001b[?25l");
        output.Flush();
        var producer = Task.Run(() =>
        {
            try
            {
                foreach (var frame in MediaConverter.ReadFrames(capture, singleFrame: false, lifetime.Token))
                    frames.Writer.TryWrite(frame);
                frames.Writer.TryComplete();
            }
            catch (Exception ex)
            {
                frames.Writer.TryComplete(ex);
            }
        });

        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.0 / options.Fps));
            PixelBuffer? frame = null;
            (int Width, int Height) lastSize = default;
            while (await timer.WaitForNextTickAsync(cancellation).ConfigureAwait(false))
            {
                bool fresh = frames.Reader.TryRead(out var latest);
                if (fresh)
                    frame = latest;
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
                    var (width, height) = Fit(frame.Width, frame.Height, size.Width, size.Height, options.Image);
                    // Resize создаёт копию, поэтому фильтры не меняют последний полученный кадр.
                    var pixels = frame.Resize(width, height);
                    pixels.ApplyFilters(options.Image);
                    terminal.Draw(new AsciiArt(pixels, options.Image, options.Format));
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
            output.Write("\u001b[0m\u001b[?25h\u001b[?1049l");
            output.Flush();
            await producer.ConfigureAwait(false);
        }
    }

    internal static (int Width, int Height) Fit(int width, int height, int columns, int rows, ImageOptions image)
    {
        (int cellWidth, int cellHeight) = image.Mode switch
        {
            RenderMode.Braille => (2, 4),
            RenderMode.Advanced => (PatternMatcher.Size, PatternMatcher.Size),
            _ => (1, 1)
        };
        bool braille = image.Mode == RenderMode.Braille;
        int availableHeight = Math.Max(1, height / (braille ? 1 : 2));
        double scale = Math.Min(1.0 / image.Scale,
            Math.Min((double)columns * cellWidth / width, (double)rows * cellHeight / availableHeight));
        return (Math.Max(1, (int)Math.Floor(width * scale)),
            Math.Max(1, (int)Math.Floor(availableHeight * scale)));
    }
}
