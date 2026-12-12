using System.Text;

namespace ASCIIPhotoConverter.Rendering;

internal static class Palette
{
    private static readonly string[] Default = Split("#@%=+;:-. ");
    private static readonly string[] Extended = BuildExtended();

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static string[] Select(ImageOptions options, OutputFormat format)
    {
        if (options.Palette is not null)
        {
            // Исторически -p задаёт символы от светлого к тёмному.
            var symbols = Split(options.Palette);
            Array.Reverse(symbols);
            return options.AutoPalette ? GlyphDensity.Sort(options.Font, symbols) : symbols;
        }

        var candidates = options.Mode == RenderMode.Super || format == OutputFormat.Portrait || options.AutoPalette
            ? Extended : Default;
        return options.AutoPalette ? GlyphDensity.Sort(options.Font, candidates) : candidates;
    }

    private static string[] Split(string text) => text.EnumerateRunes().Select(r => r.ToString()).ToArray();

    private static string[] BuildExtended()
    {
        // Сохраняем порядок уникальных символов старой палитры super.
        const string symbols = """ .,'`:;!itlj-_^/\()[]{}<>~"+=srnuvcoxzaeEFPpbdqghkyBDOQGHKSMWNMWVZXCL#@%&█▓▒░""";
        return symbols.Concat(Enumerable.Range(0x2580, 32).Select(n => (char)n))
            .Concat(Enumerable.Range(0x2500, 128).Select(n => (char)n))
            .Distinct().Select(c => c.ToString()).ToArray();
    }
}
