using SkiaSharp;

namespace DaocUiForge.Core.Render;

internal enum HAlign { Start, Center, End }

internal enum VAlign { Top, Center }

/// <summary>
/// Draws labels the way the CLIENT lays them out: the first baseline sits one
/// whole ascender below the top of the element, and every further line one
/// line advance below that. No CSS line box, no half-leading.
///
/// The HTML original had a flex box with <c>line-height</c> = the font's line
/// height and centred the text inside it, because a browser has no way to be
/// told a baseline. Measured against the running game that puts the text one
/// to three pixels too high on top of drawing it too small.
///
/// The ascender is rounded UP to whole pixels, which is what a rasteriser
/// hands back for an integer pixel size (FreeType's <c>FT_PIX_CEIL</c>, GDI's
/// <c>tmAscent</c>). Without the rounding the four labels of summary.xml land
/// one pixel high.
/// </summary>
internal static class TextDrawer
{
    /// <returns>
    /// Width of the widest line. Callers need it for elements without
    /// &lt;Width&gt;: in the original the text content determined the width of
    /// the box there (CSS shrink-to-fit).
    /// </returns>
    public static float Draw(SKCanvas canvas, FontProvider fonts, string? fontName,
        string text, SKRect box, SKColor color,
        HAlign hAlign = HAlign.Start, VAlign vAlign = VAlign.Center,
        float padLeft = 0, float padRight = 0)
    {
        if (string.IsNullOrEmpty(text)) return 0;

        using var paint = new SKPaint
        {
            Typeface = fonts.Typeface(fontName),
            TextSize = fonts.SizePx(fontName),
            Color = Faded(fonts, color),
            IsAntialias = true,
        };

        float line = ClientLineHeight(fonts, fontName);
        float ascent = MathF.Ceiling(-paint.FontMetrics.Ascent);

        // white-space:pre — line breaks count, but nothing is wrapped.
        var lines = text.Split('\n');
        float blockTop = vAlign == VAlign.Center
            ? MathF.Floor(box.Top + (box.Height - lines.Length * line) / 2f)
            : box.Top;

        float widest = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string s = lines[i];
            if (s.Length == 0) continue;

            float width = ClientWidth(paint, s);
            if (width > widest) widest = width;
            float x = hAlign switch
            {
                HAlign.Center => MathF.Floor(box.Left + (box.Width - InkWidth(paint, s)) / 2f),
                HAlign.End => box.Right - width - padRight,
                _ => box.Left + padLeft,
            };
            float baseline = blockTop + i * line + ascent;

            DrawGlyphs(canvas, paint, s, x, baseline);
        }
        return widest;
    }

    /// <summary>
    /// Height of one chat line without &lt;LinePadding&gt;: ascender and descender
    /// each rounded up. Measured in game: 15 px per line at font size 10, padding 1.
    /// </summary>
    public static float ClientLineHeight(FontProvider fonts, string? fontName)
    {
        using var paint = new SKPaint { Typeface = fonts.Typeface(fontName), TextSize = fonts.SizePx(fontName) };
        return MathF.Ceiling(-paint.FontMetrics.Ascent) + MathF.Ceiling(paint.FontMetrics.Descent);
    }

    /// <summary>
    /// Width of a line when every glyph advance goes up to the next whole pixel,
    /// which is how the client spaces all of its text. Measured in game on the
    /// chat log, the button captions and the labels.
    /// </summary>
    public static float ClientWidth(FontProvider fonts, string? fontName, string text)
    {
        using var paint = new SKPaint { Typeface = fonts.Typeface(fontName), TextSize = fonts.SizePx(fontName) };
        return ClientWidth(paint, text);
    }

    /// <summary>
    /// The client leaves out the letters that do not fit into the width of a label, rather
    /// than cutting one in half ("Tokahelfe" in custom1_window).
    /// </summary>
    public static string Fit(FontProvider fonts, string? fontName, string text, float width)
    {
        using var paint = new SKPaint { Typeface = fonts.Typeface(fontName), TextSize = fonts.SizePx(fontName) };
        return string.Join('\n', text.Split('\n').Select(line =>
        {
            while (line.Length > 1 && InkWidth(paint, line) > width) line = line[..^1];
            return line;
        }));
    }

    private static SKColor Faded(FontProvider fonts, SKColor color) =>
        color.WithAlpha((byte)MathF.Round(color.Alpha * fonts.Alpha));

    private static float ClientWidth(SKPaint paint, string text) =>
        text.Sum(ch => Advance(paint, ch.ToString()));

    /// <summary>
    /// The next whole pixel, also from a whole one: a digit of exactly 6.0 px
    /// takes 7 in game.
    /// </summary>
    private static float Advance(SKPaint paint, string glyph) =>
        MathF.Floor(paint.MeasureText(glyph) + 0.001f) + 1;

    /// <summary>
    /// Width the client centres by: the last glyph counts only up to its ink,
    /// rounded up. Fits all 54 centred texts measured in game.
    /// </summary>
    private static float InkWidth(SKPaint paint, string text)
    {
        string last = text[^1..];
        using var path = paint.GetTextPath(last, 0, 0);
        float width = ClientWidth(paint, text);
        return path.IsEmpty ? width : width - Advance(paint, last) + MathF.Ceiling(path.TightBounds.Right);
    }

    /// <summary>One line, every glyph on a whole pixel. Returns the x behind it.</summary>
    private static float DrawGlyphs(SKCanvas canvas, SKPaint paint, string text, float x, float baseline)
    {
        foreach (char ch in text)
        {
            string glyph = ch.ToString();
            // As a path: Skia's own glyph rendering thickens light text, the
            // client's does not.
            using (var path = paint.GetTextPath(glyph, x, baseline))
                canvas.DrawPath(path, paint);
            x += Advance(paint, glyph);
        }
        return x;
    }

    /// <summary>
    /// Break text at spaces so that no line is wider than <paramref name="width"/>,
    /// as the client does inside a text area.
    /// </summary>
    public static string Wrap(FontProvider fonts, string? fontName, string text, float width)
    {
        using var paint = new SKPaint { Typeface = fonts.Typeface(fontName), TextSize = fonts.SizePx(fontName) };
        var lines = new List<string>();
        foreach (string source in text.Split('\n'))
        {
            string line = "";
            foreach (string word in source.Split(' '))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && ClientWidth(paint, longer) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = longer;
            }
            lines.Add(line);
        }
        return string.Join('\n', lines);
    }

    /// <summary>One line with whole-pixel glyph advances, see <see cref="ClientWidth"/>.</summary>
    public static void DrawClientLine(SKCanvas canvas, FontProvider fonts, string? fontName,
        string text, float x, float top, SKColor color)
    {
        using var paint = new SKPaint
        {
            Typeface = fonts.Typeface(fontName),
            TextSize = fonts.SizePx(fontName),
            Color = Faded(fonts, color),
            IsAntialias = true,
        };
        float baseline = top + MathF.Ceiling(-paint.FontMetrics.Ascent);
        DrawGlyphs(canvas, paint, text, x, baseline);
    }

    /// <summary>A run of text with its own colour inside one line.</summary>
    /// <param name="Text">The content.</param>
    /// <param name="Color">Colour of this run.</param>
    /// <param name="Underline">Underlined (hotspots in the original).</param>
    public readonly record struct Run(string Text, SKColor Color, bool Underline = false);

    /// <summary>
    /// Lay several runs out one after another on a single line. The text area
    /// needs this for &lt;HasHotspots&gt;: the colour changes mid-line there
    /// without the text flow changing.
    /// </summary>
    public static void DrawRuns(SKCanvas canvas, FontProvider fonts, string? fontName,
        IReadOnlyList<Run> runs, SKRect box)
    {
        if (runs.Count == 0) return;

        using var paint = new SKPaint
        {
            Typeface = fonts.Typeface(fontName),
            TextSize = fonts.SizePx(fontName),
            IsAntialias = true,
        };

        float baseline = box.Top + MathF.Ceiling(-paint.FontMetrics.Ascent);

        float x = box.Left;
        foreach (var run in runs)
        {
            if (run.Text.Length == 0) continue;
            float w = ClientWidth(paint, run.Text);
            paint.Color = Faded(fonts, run.Color);
            DrawGlyphs(canvas, paint, run.Text, x, baseline);

            if (run.Underline)
            {
                using var u = new SKPaint
                {
                    Color = run.Color, IsStroke = true, StrokeWidth = 1, IsAntialias = false,
                };
                float uy = MathF.Round(baseline + 1.5f) + 0.5f;
                canvas.DrawLine(x, uy, x + w, uy, u);
            }
            x += w;
            if (x > box.Right) break;
        }
    }
}
