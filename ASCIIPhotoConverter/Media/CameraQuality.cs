namespace ASCIIPhotoConverter.Media;

internal static class CameraQuality
{
    private static readonly int[] Fonts = [16, 14, 12, 10, 9, 8, 7, 6, 5, 4];

    public const int Maximum = 10;
    public static int DefaultJobs => Math.Clamp(Environment.ProcessorCount, 1, 12);

    public static int FontSize(int quality) => Fonts[quality - 1];

    public static (int Width, int Height) FrameSize(ConversionOptions options)
    {
        int font = FontSize(options.Quality);
        return (Math.Max(1, options.CameraWidth * Fonts[^1] / font),
            Math.Max(1, options.CameraHeight * Fonts[^1] / font));
    }
}
