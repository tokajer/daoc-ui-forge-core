using DaocUiForge.Core.Model;
using SkiaSharp;

namespace DaocUiForge.Core.Render;

/// <summary>
/// A spell, style, skill or item icon put together the way the client does it: a
/// cell of an icon sheet, a frame, arrows along the edge and a mark in the corner.
/// The sheets come from the package and otherwise from the game folder.
///
/// <para>The code is a row of the client's <c>icons.csv</c> without its first two
/// columns: base, frame, up left, up, up right, right, down right, down, left, mark.
/// -1 is none, and what is missing at the end is none too.</para>
/// </summary>
public static class GameIcon
{
    /// <summary>The sheet of every hundred icons, 10 x 10 of 32 px each.</summary>
    private static readonly string[] Sheets =
    {
        "spl", "spl", "spl", "spl", "spl", "cbt", "cbt", "cbt", "cbt", "wpn",
        "wpn", "wpn", "itm", "itm", "itm", "itm", "skl", "wpn", "spl", "itm",
    };

    private static readonly SKPointI[] Arrows =
        { new(0, 0), new(11, 0), new(22, 0), new(22, 11), new(22, 22), new(11, 22), new(0, 11) };

    private static readonly SKPaint Pixels = new() { FilterQuality = SKFilterQuality.None };

    /// <summary>False when the sheet is neither in the package nor in the game folder.</summary>
    public static bool Draw(SKCanvas canvas, RenderContext ctx, string code, SKRect box)
    {
        if (!ctx.Icons.TryGetValue(code, out var icon)) ctx.Icons[code] = icon = Build(ctx.Textures, code);
        if (icon is null) return false;
        // At half the size the client takes the first of every two pixels, not the second.
        var source = box.Width < 32 ? new SKRect(-0.5f, -0.5f, 31.5f, 31.5f) : new SKRect(0, 0, 32, 32);
        using var shader = icon.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp,
            SKMatrix.CreateScaleTranslation(box.Width / 32, box.Height / 32,
                box.Left - source.Left * box.Width / 32, box.Top - source.Top * box.Height / 32));
        using var paint = new SKPaint { Shader = shader, FilterQuality = SKFilterQuality.None, ColorF = new SKColorF(0, 0, 0, ctx.Textures.Alpha) };
        canvas.DrawRect(box, paint);
        return true;
    }

    private static SKBitmap? Build(TextureCache textures, string code)
    {
        int[] parts = code.Split(',').Select(p => int.TryParse(p, out int n) ? n : -1).ToArray();
        int Part(int i) => i < parts.Length ? parts[i] : -1;

        int id = Part(0), hundred = id / 100;
        if (id < 0 || hundred >= Sheets.Length
            || textures.Load($"icons/{Sheets[hundred]}_{hundred * 100}.bmp") is not { } sheet) return null;

        var icon = new SKBitmap(new SKImageInfo(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(icon);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(sheet, SKRect.Create(id % 10 * 32, id % 100 / 10 * 32, 32, 32), new SKRect(0, 0, 32, 32), Pixels);

        void Glyph(string file, int number, int columns, int w, int h, int x, int y, SKColor? key = null)
        {
            if (number < 0 || textures.Load($"icons/{file}.bmp") is not { } marks) return;
            var hole = key ?? marks.GetPixel(0, 0);
            for (int gy = 0; gy < h; gy++)
            for (int gx = 0; gx < w; gx++)
            {
                int sx = number % columns * w + gx, sy = number / columns * h + gy;
                if (sx >= marks.Width || sy >= marks.Height) continue;
                var c = marks.GetPixel(sx, sy);
                if (c != hole) icon.SetPixel(x + gx, y + gy, c);
            }
        }

        // A frame is a cell with a hole in the middle; a cell of one colour is no frame at all.
        if (Part(1) is >= 0 and < 20 and var frame && textures.Load("icons/brdr_0.bmp") is { } frames)
            Glyph("brdr_0", frame, 10, 32, 32, 0, 0, frames.GetPixel(frame % 10 * 32 + 16, frame / 10 * 32 + 16));
        for (int i = 0; i < Arrows.Length; i++) Glyph("wgsm_0", Part(2 + i), 13, 10, 10, Arrows[i].X, Arrows[i].Y);
        Glyph("wglg_100", Part(9) - 100, 7, 20, 12, 12, 20);
        return icon;
    }
}
