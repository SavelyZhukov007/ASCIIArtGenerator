using System.Diagnostics;

namespace ASCIIPhotoConverter.Media;

internal sealed class ConversionProgress : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Task? reporter;
    private readonly TextWriter? output;
    private long frames;
    private int finalizing;

    public ConversionProgress(TextWriter? output, double expectedFrames)
    {
        this.output = output;
        if (output is not null)
            reporter = Report(output, expectedFrames);
    }

    public void FrameWritten() => Interlocked.Increment(ref frames);
    public void Finalizing() => Interlocked.Exchange(ref finalizing, 1);

    private async Task Report(TextWriter output, double expectedFrames)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stop.Token).ConfigureAwait(false);
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            do
            {
                long count = Interlocked.Read(ref frames);
                double portion = expectedFrames > 0 ? Math.Min(0.99, count / expectedFrames) : 0;
                string status = expectedFrames > 0 ? $"{portion:P0}" : $"{count} кадров";
                if (Volatile.Read(ref finalizing) != 0)
                    output.WriteLine($"Обработка {status} · завершение записи");
                else if (portion > 0)
                {
                    double seconds = Math.Clamp(clock.Elapsed.TotalSeconds * (1 - portion) / portion, 0, TimeSpan.MaxValue.TotalSeconds / 2);
                    var remaining = TimeSpan.FromSeconds(seconds);
                    output.WriteLine($"Обработка {status} · осталось примерно {remaining:hh\\:mm\\:ss}");
                }
                else
                    output.WriteLine($"Обработка {status} · оставшееся время пока неизвестно");
                output.Flush();
            }
            while (await timer.WaitForNextTickAsync(stop.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
    }

    public void Complete()
    {
        stop.Cancel();
        reporter?.GetAwaiter().GetResult();
        if (clock.Elapsed >= TimeSpan.FromSeconds(5))
            output?.WriteLine("Обработка 100% · запись завершена");
    }

    public void Dispose()
    {
        stop.Cancel();
        reporter?.GetAwaiter().GetResult();
        stop.Dispose();
    }
}
