using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using SkiaSharp;
using static DaocUiForge.Core.Render.RenderMath;

namespace DaocUiForge.Core.Render;

/// <summary>What the client shows on top of a window: the menu of a combo box, and tooltips.</summary>
public static class Overlays
{
    private const string TooltipFont = "myriadpro-semibold11";

    /// <summary>
    /// The open menu of a combo box, or null when the client has nothing to list.
    /// The caller puts it below the field, left-aligned with it.
    /// </summary>
    /// <param name="hovered">The row under the mouse; -1 marks the selected one.</param>
    public static SKBitmap? Menu(RenderContext ctx, XElement combo, int hovered)
    {
        if (ClientData.ChoicesOf(combo, ctx.Options.MapRegion) is not { } choices) return null;
        var menu = ctx.FindTemplate(Xml.Tx(ctx.FindTemplate(Xml.Tx(combo, "TemplateName"), "ComboBoxTemplate"),
            "MenuTemplate"), "MenuTemplate");
        if (menu is null) return null;

        int width = (int)Num(Xml.Tx(menu, "Width"), 120), height = RowHeight(menu);
        int marked = hovered >= 0 ? hovered : ctx.Options.Picked.GetValueOrDefault(combo, choices.Default);
        var font = Xml.Sub(menu, "Font");
        var rows = FourthQuickbar.Rows(combo, choices.Items, ctx.Options);

        var bmp = new SKBitmap(new SKImageInfo(width, height * choices.Items.Count, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        // The menu is as transparent as the window it belongs to.
        if (ctx.Options.Look is { } look)
            (ctx.Textures.Alpha, ctx.Fonts.Alpha) = (look.WindowAlpha / 100f, look.FontAlpha / 100f);
        for (int i = 0; i < choices.Items.Count; i++)
        {
            canvas.Save();
            canvas.Translate(0, i * height);
            NineSlice.DrawArea(canvas, ctx.Textures, menu, width, height, i == marked ? "Highlit" : "Normal");
            TextDrawer.Draw(canvas, ctx.Fonts, Xml.NameOf(font), rows[i], new SKRect(0, 0, width, height),
                ColorOf(font, i == marked ? "ColorHighlit" : "ColorNormal", SKColors.White), HAlign.Center, VAlign.Center);
            canvas.Restore();
        }
        (ctx.Textures.Alpha, ctx.Fonts.Alpha) = (1, 1);
        return bmp;
    }

    /// <summary>Height of one row of the menu that belongs to a combo box.</summary>
    public static int MenuRow(RenderContext ctx, XElement combo) =>
        RowHeight(ctx.FindTemplate(Xml.Tx(ctx.FindTemplate(Xml.Tx(combo, "TemplateName"), "ComboBoxTemplate"),
            "MenuTemplate"), "MenuTemplate"));

    private static int RowHeight(XElement? menu) => (int)Num(Xml.Tx(menu, "Height"), 18);

    /// <summary>
    /// The tooltip of an element, or null. One line is white, on the template
    /// <c>tool_tip_background</c>; the values of the character stand in the frame of
    /// the Eden launcher. What is added is green, what is taken is red.
    /// </summary>
    public static SKBitmap? Tooltip(RenderContext ctx, XElement def)
    {
        var lines = ClientData.TooltipLines(Xml.Tx(def, "ToolTipID"),
            adapter => SampleData.For(adapter, 0, ctx.Reference) ?? "", ctx.Reference.BuffOf,
            adapter => ctx.Reference.Bonuses.GetValueOrDefault(adapter));
        if (lines.Count == 0) return null;

        return lines.Count == 1 ? Tooltip(ctx, new[] { new[] { (lines[0].Words, SKColors.White) } }) : ValueTooltip(ctx, def, lines);
    }

    /// <summary>
    /// The tooltip of an attribute or resistance as the Eden launcher draws it, measured in
    /// game: a round frame, a larger first line, every other row tinted. The font is the
    /// one the window writes its values in.
    /// </summary>
    private static SKBitmap ValueTooltip(RenderContext ctx, XElement def, IReadOnlyList<(string Number, string Words)> lines)
    {
        const float pitch = 14.5f, left = 9;
        string font = def.Parent?.Elements("ScalarLabelDef").Select(e => Xml.Tx(e, "FontName"))
            .FirstOrDefault(f => f.Length > 0) ?? TooltipFont;
        using var paint = new SKPaint { Typeface = ctx.Fonts.Typeface(font), IsAntialias = true, SubpixelText = true };

        IEnumerable<(string Text, SKColor Color)> Runs((string Number, string Words) line)
        {
            string number = line.Number;
            // A resistance starts with a sign too, but only what is added to the base has a colour.
            if (line.Words.EndsWith("Bonus", StringComparison.Ordinal) || line.Words.EndsWith("Debuffs", StringComparison.Ordinal))
            {
                string[] parts = number.Split('/');
                yield return (parts[0], number[0] == '+' ? new SKColor(0, 255, 0) : new SKColor(255, 0, 0));
                if (parts.Length > 1) { yield return ("/", Words); yield return (parts[1], SKColors.White); }
            }
            else yield return (number, SKColors.White);
            yield return (line.Words, Words);
        }

        float Size(int i) => i == 0 ? 13 : 11;
        float widest = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            paint.TextSize = Size(i);
            widest = MathF.Max(widest, Runs(lines[i]).Sum(r => paint.MeasureText(r.Text)));
        }
        int width = (int)MathF.Ceiling(widest + 2 * left), height = (int)(32 + pitch * (lines.Count - 1));

        var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        var frame = new SKRect(0.5f, 0.5f, width - 0.5f, height - 0.5f);
        paint.Color = new SKColor(12, 12, 12, 245);
        canvas.DrawRoundRect(frame, 6, 6, paint);
        (paint.Style, paint.Color) = (SKPaintStyle.Stroke, new SKColor(204, 205, 210));
        canvas.DrawRoundRect(frame, 6, 6, paint);
        paint.Style = SKPaintStyle.Fill;

        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0 && i % 2 == 0)
            {
                paint.Color = SKColors.White.WithAlpha(10);
                float top = 25.5f + pitch * (i - 1);
                canvas.DrawRoundRect(new SKRect(5, top, width - 5, top + pitch), 3, 3, paint);
            }
            paint.TextSize = Size(i);
            float x = left, baseline = i == 0 ? 20 : MathF.Floor(37 + pitch * (i - 1));
            foreach (var (text, color) in Runs(lines[i]))
            {
                paint.Color = color;
                using (var path = paint.GetTextPath(text, x, baseline)) canvas.DrawPath(path, paint);
                x += paint.MeasureText(text);
            }
        }
        return bmp;
    }

    /// <summary>
    /// The tooltip of a spell effect: its name, the facts, what it does in yellow,
    /// and the time left.
    /// </summary>
    public static SKBitmap Tooltip(RenderContext ctx, SpellEffect effect)
    {
        const float room = 192;
        var lines = new List<(string, SKColor)[]> { new[] { (effect.Name, SKColors.White) }, Blank };
        foreach (string fact in effect.Facts)
        {
            int cut = fact.IndexOf(": ", StringComparison.Ordinal) + 2;
            lines.Add(new[] { (fact[..cut], Words), (fact[cut..], SKColors.White) });
        }
        lines.Add(Blank);
        foreach (string line in TextDrawer.Wrap(ctx.Fonts, TooltipFont, effect.Text, room).Split('\n'))
            lines.Add(new[] { (line, new SKColor(246, 239, 0)) });
        lines.Add(Blank);
        lines.Add(new[] { ("Right-click for more information.", Words) });
        if (effect.Seconds > 0) lines.Add(new[] { ($"Duration - {effect.Seconds / 60}:{effect.Seconds % 60:00}", Words) });
        return Tooltip(ctx, lines);
    }

    private static readonly SKColor Words = new(200, 200, 200);

    private static readonly (string, SKColor)[] Blank = Array.Empty<(string, SKColor)>();

    private static SKBitmap Tooltip(RenderContext ctx, IReadOnlyList<(string Text, SKColor Color)[]> lines)
    {
        const int advance = 12, padding = 5;
        float Width(string s) => TextDrawer.ClientWidth(ctx.Fonts, TooltipFont, s);
        int width = (int)MathF.Ceiling(lines.Max(l => l.Sum(r => Width(r.Text)))) + 2 * padding;
        int height = lines.Count * advance + 2 * padding;

        var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        // The client fades the frame, not the text: its [ToolTips] setting starts at three quarters.
        using (var faded = new SKPaint { Color = SKColors.White.WithAlpha(191) })
        {
            canvas.SaveLayer(faded);
            if (!NineSlice.DrawTemplate(canvas, ctx.Textures, ctx.FindTemplate("tool_tip_background"), width, height))
                canvas.Clear(SKColors.Black);
            canvas.Restore();
        }
        for (int i = 0; i < lines.Count; i++)
        {
            float x = padding;
            foreach (var (text, color) in lines[i])
            {
                TextDrawer.DrawClientLine(canvas, ctx.Fonts, TooltipFont, text, x, padding + i * advance, color);
                x += Width(text);
            }
        }
        return bmp;
    }
}
