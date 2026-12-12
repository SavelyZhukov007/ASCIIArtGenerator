namespace ASCIIPhotoConverter;

internal enum OutputFormat { Text, ColorText, Html, Portrait, Copy, TextImage, Ansi, Svg, Video, Gif }
internal enum RenderMode { Standard, FloydSteinberg, Bayer, Advanced, Super, Braille }
internal enum InputKind { Still, Media, Batch, Camera }
internal enum FrameInterpolation { Auto, Motion, Duplicate }
internal enum EncodingSpeed { Fast, Balanced, Quality }

internal sealed record ImageOptions(
    int Scale = 4,
    string? Palette = null,
    RenderMode Mode = RenderMode.Standard,
    int Brightness = 0,
    int Contrast = 0,
    bool Invert = false,
    bool Sharpen = false,
    bool AutoPalette = false,
    string Font = "Courier New",
    int Jobs = 1,
    bool Gpu = false,
    int? Foreground = null,
    int? Background = null);

internal sealed record ConversionOptions(
    string InputPath, string OutputPath, OutputFormat Format, ImageOptions Image,
    InputKind Kind = InputKind.Still, int Fps = 15, int CameraWidth = 1920, int CameraHeight = 1080, bool InTerminal = false,
    int Quality = Media.CameraQuality.Maximum, bool FpsExplicit = false,
    FrameInterpolation Interpolation = FrameInterpolation.Auto, EncodingSpeed Speed = EncodingSpeed.Balanced, bool Quick = false);
