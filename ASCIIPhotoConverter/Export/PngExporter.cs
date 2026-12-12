using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.Versioning;
using ASCIIPhotoConverter.Rendering;

namespace ASCIIPhotoConverter.Export;

[SupportedOSPlatform("windows")]
internal static class PngExporter
{
    public static void WriteText(Stream input, Stream output)
    {
        using var reader = new StreamReader(input, leaveOpen: true);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
            lines.Add(line);
        if (lines.Count == 0)
            throw new InvalidDataException("Текстовый файл пуст.");

        using var font = new Font("Courier New", 12);
        int longest = lines.Max(line => line.Length);
        SizeF size = Measure(new string('W', Math.Max(1, longest)), font);
        int width = checked((int)Math.Ceiling(size.Width));
        int height = checked((int)Math.Ceiling(size.Height * lines.Count));

        using var bitmap = CreateCanvas(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float lineHeight = font.GetHeight(graphics);
            for (int i = 0; i < lines.Count; i++)
                graphics.DrawString(lines[i], font, Brushes.Black, 0, i * lineHeight);
        }
        bitmap.Save(output, ImageFormat.Png);
    }

    public static void WritePortrait(AsciiArt art, Stream output, int fontSize = 12, int? background = null)
    {
        using var font = new Font(art.Options.Font, fontSize, FontStyle.Regular, GraphicsUnit.Pixel);
        Size cell = Size.Ceiling(Measure("W", font));
        if (art.Options.Mode == RenderMode.Braille || background.HasValue)
            cell = new Size(fontSize / 2, fontSize);
        using var bitmap = CreateCanvas(checked(art.Width * cell.Width), checked(art.Height * cell.Height));
        using (var graphics = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(Color.Black))
        {
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int? fill = art.Options.Background ?? background;
            if (fill.HasValue)
                graphics.Clear(Color.FromArgb(unchecked((int)0xFF000000) | fill.Value));
            int y = 0;
            foreach (var row in art.Rows())
            {
                for (int x = 0; x < row.Length; x++)
                {
                    if (row[x].Color.A == 0)
                        continue;

                    brush.Color = Color.FromArgb(row[x].Color.Argb);
                    if (art.Options.Mode == RenderMode.Braille || background.HasValue)
                        graphics.DrawString(row[x].Symbol, font, brush, x * cell.Width, y, StringFormat.GenericTypographic);
                    else
                        graphics.DrawString(row[x].Symbol, font, brush, x * cell.Width, y);
                }
                y += cell.Height;
            }
        }
        // GDI+ записывает PNG в seekable-поток. Для кодировщика кадр сначала собирается в памяти.
        if (output.CanSeek)
            bitmap.Save(output, ImageFormat.Png);
        else
        {
            using var frame = new MemoryStream();
            bitmap.Save(frame, ImageFormat.Png);
            frame.WriteTo(output);
        }
    }

    private static SizeF Measure(string text, Font font)
    {
        using var bitmap = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        return graphics.MeasureString(text, font);
    }

    private static Bitmap CreateCanvas(int width, int height)
    {
        if ((long)width * height > int.MaxValue / 4)
            throw new InvalidDataException("Для PNG требуется более 2 ГБ. Уменьшите текст или увеличьте -s.");
        return new Bitmap(width, height, PixelFormat.Format32bppArgb);
    }
}
