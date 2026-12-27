using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using SkiaSharp;
using static DaocUiForge.Core.Render.RenderMath;

namespace DaocUiForge.Core.Render;

/// <summary>What the client shows on top of a window: the menu of a combo box, and tooltips.</summary>
public static class Overlays
{
    private const string TooltipFont = "myriadpro-semibold10";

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

        var bmp = new SKBitmap(new SKImageInfo(width, height * choices.Items.Count, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        for (int i = 0; i < choices.Items.Count; i++)
        {
            canvas.Save();
            canvas.Translate(0, i * height);
            NineSlice.DrawArea(canvas, ctx.Textures, menu, width, height, i == marked ? "Highlit" : "Normal");
            TextDrawer.Draw(canvas, ctx.Fonts, Xml.NameOf(font), choices.Items[i], new SKRect(0, 0, width, height),
                ColorOf(font, i == marked ? "ColorHighlit" : "ColorNormal", SKColors.White), HAlign.Center, VAlign.Center);
            canvas.Restore();
        }
        return bmp;
    }

    /// <summary>Height of one row of the menu that belongs to a combo box.</summary>
    public static int MenuRow(RenderContext ctx, XElement combo) =>
        RowHeight(ctx.FindTemplate(Xml.Tx(ctx.FindTemplate(Xml.Tx(combo, "TemplateName"), "ComboBoxTemplate"),
            "MenuTemplate"), "MenuTemplate"));

    private static int RowHeight(XElement? menu) => (int)Num(Xml.Tx(menu, "Height"), 18);

    /// <summary>
    /// The tooltip of an element, or null. The client draws the numbers white and
    /// the words light grey, on the template <c>tool_tip_background</c>.
    /// </summary>
    public static SKBitmap? Tooltip(RenderContext ctx, XElement def)
    {
        var lines = ClientData.TooltipLines(Xml.Tx(def, "ToolTipID"),
            adapter => SampleData.For(adapter, 0, ctx.Reference) ?? "");
        if (lines.Count == 0) return null;

        const int padding = 5, advance = 12;
        float Width(string s) => TextDrawer.ClientWidth(ctx.Fonts, TooltipFont, s);
        int width = (int)MathF.Ceiling(lines.Max(l => Width(l.Number) + Width(l.Words))) + 2 * padding;
        int height = lines.Count * advance + 8;

        var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        if (!NineSlice.DrawTemplate(canvas, ctx.Textures, ctx.FindTemplate("tool_tip_background"), width, height))
            canvas.Clear(new SKColor(0, 0, 0, 200));
        for (int i = 0; i < lines.Count; i++)
        {
            float y = 4 + i * advance;
            TextDrawer.DrawClientLine(canvas, ctx.Fonts, TooltipFont, lines[i].Number, padding, y, SKColors.White);
            TextDrawer.DrawClientLine(canvas, ctx.Fonts, TooltipFont, lines[i].Words,
                padding + Width(lines[i].Number), y, new SKColor(200, 200, 200));
        }
        return bmp;
    }
}
