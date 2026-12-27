using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using SkiaSharp;

namespace DaocUiForge.Core.Render;

/// <summary>
/// The quickbars, the fourth one of Eden included, and the row of spell effects. The client draws them itself,
/// the quickbars on <c>oldstyle/hbar_horz.bmp</c>, so they belong to no package and
/// can be looked at in the game view only. Places and colours are measured in the
/// running client.
/// </summary>
public static class ClientBars
{
    private const string Picture = "oldstyle/hbar_horz.bmp", Font = "myriadpro-semibold10";

    /// <summary>Slots of a bar, and how far apart they are.</summary>
    private const int Slots = 10, Pitch = 34;

    /// <summary>Pages of a bar. After the last comes the first again.</summary>
    public const int Pages = 10;

    private const int Icon = 32;

    public static IReadOnlyList<WindowDef> Quickbars { get; } =
        new[] { "quickbar", "quickbar2", "quickbar3", "quickbar4" }.Select(id => Create(id, 373, 42)).ToList();

    public static WindowDef Effects { get; } = Create("spelleffect", 10 * Icon, Icon);

    internal static WindowDef Create(string id, int width, int height)
    {
        var doc = XDocument.Parse(
            $"<WindowTemplate><Name>{id}</Name><Width>{width}</Width><Height>{height}</Height></WindowTemplate>");
        return new WindowDef { Id = id, Name = id, File = "", Doc = doc, Node = doc.Root! };
    }

    /// <summary>The symbols left of the slots, a character for a pixel: grip, turn, page down and page up.</summary>
    private static readonly (int X, int Y, string[] Rows)[] Symbols =
    {
        (3, 1, new[] { "...#..#", "..#..#.", ".#..#..", "#..#..#", "..#..#.", ".#..#..", "#..#..." }),
        (23, 1, new[] { "..###..", ".#...#.", "#.....#", "#.....#", "#.....#", ".#...#.", "..###.." }),
        (4, 15, new[] { "#...#", ".#.#.", "..#..", ".....", "#...#", ".#.#.", "..#..", ".....", "#...#", ".#.#.", "..#.." }),
        (23, 15, new[] { "..#..", ".#.#.", "#...#", ".....", "..#..", ".#.#.", "#...#", ".....", "..#..", ".#.#.", "#...#" }),
    };

    /// <summary>What a click on a quickbar turns: 1 for the next page, -1 for the one before, 0 beside the arrows.</summary>
    public static int PageStep(WindowDef win, double x, double y) =>
        !Quickbars.Contains(win) || y is < 13 or >= 39 ? 0
        : x is >= 1 and < 12 ? -1
        : x is >= 20 and < 31 ? 1 : 0;

    /// <param name="page">Counted from 0.</param>
    public static SKBitmap RenderQuickbar(RenderContext ctx, int bar, int page = 0)
    {
        var bmp = Empty(373, 42);
        using var canvas = new SKCanvas(bmp);

        if (ctx.Textures.Load(Picture) is { } strip)
        {
            // White is the hole in it.
            using var keyed = new SKBitmap(new SKImageInfo(strip.Width, strip.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            for (int y = 0; y < strip.Height; y++)
            for (int x = 0; x < strip.Width; x++)
            {
                var c = strip.GetPixel(x, y);
                keyed.SetPixel(x, y, c is { Red: 255, Green: 255, Blue: 255 } ? SKColors.Transparent : c.WithAlpha(196));
            }
            canvas.DrawBitmap(keyed, 1, 0);
        }
        else
        {
            using var paint = new SKPaint { Color = new SKColor(21, 21, 21, 196) };
            canvas.DrawRect(32, 0, Slots * Pitch, 9, paint);
        }

        foreach (var (left, top, rows) in Symbols)
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] == '#') bmp.SetPixel(left + x, top + y, new SKColor(0xD0, 0xD0, 0xD0, 0xD0));
        TextDrawer.DrawClientLine(canvas, ctx.Fonts, Font, $"{page + 1}", 13, 13, SKColors.White);

        if (!ctx.Options.ShowSampleData) return bmp;
        var icons = ctx.Reference.Quickbars.ElementAtOrDefault(bar) ?? Array.Empty<string>();
        for (int i = 0; i < Slots; i++)
            if (icons.ElementAtOrDefault(page * Slots + i) is { Length: > 0 } icon) Draw(canvas, ctx, icon, 33 + i * Pitch, 9);
        return bmp;
    }

    public static SKBitmap RenderEffects(RenderContext ctx)
    {
        var effects = ctx.Options.ShowSampleData ? ctx.Reference.Effects : Array.Empty<SpellEffect>();
        var bmp = Empty(Math.Max(1, effects.Count) * Icon, Icon);
        using var canvas = new SKCanvas(bmp);
        using var black = new SKPaint { Color = SKColors.Black };

        for (int i = 0; i < effects.Count; i++)
        {
            int seconds = effects[i].Seconds;
            Draw(canvas, ctx, effects[i].Icon, i * Icon, 0);
            if (seconds <= 0) continue;
            string left = seconds >= 60 ? $"{seconds / 60}m" : $"{seconds}s";
            canvas.DrawRect(i * Icon + 3, 20, TextDrawer.ClientWidth(ctx.Fonts, Font, left) + 1, 9, black);
            TextDrawer.DrawClientLine(canvas, ctx.Fonts, Font, left, i * Icon + 3, 20, SKColors.White);
        }
        return bmp;
    }

    /// <summary>The effect at a place in the row, or null.</summary>
    public static SpellEffect? EffectAt(RenderContext ctx, double x) =>
        ctx.Options.ShowSampleData ? ctx.Reference.Effects.ElementAtOrDefault((int)Math.Floor(x / Icon)) : null;

    private static void Draw(SKCanvas canvas, RenderContext ctx, string code, int x, int y)
    {
        var box = SKRect.Create(x, y, Icon, Icon);
        if (GameIcon.Draw(canvas, ctx, code, box)) return;
        Placeholders.Fill(canvas, box, Placeholders.Neutral(31));
        Placeholders.Border(canvas, box, Placeholders.Neutral(77));
    }

    private static SKBitmap Empty(int width, int height)
    {
        var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        bmp.Erase(SKColors.Transparent);
        return bmp;
    }
}

/// <summary>What the client puts on the screen without a window in the package.</summary>
public static class ClientWindows
{
    public static WindowDef? Find(Package pkg, string id) =>
        id == Inventory.Window.Id ? Inventory.Available(pkg) ? Inventory.Window : null
        : ClientBars.Quickbars.Append(ClientBars.Effects).FirstOrDefault(w => w.Id == id);

    /// <summary>The picture, or null for a window of the package.</summary>
    /// <param name="page">The page of a quickbar, counted from 0.</param>
    public static SKBitmap? Render(RenderContext ctx, WindowDef win, int page = 0)
    {
        if (win == Inventory.Window) return Inventory.Render(ctx);
        if (win == ClientBars.Effects) return ClientBars.RenderEffects(ctx);
        int bar = ClientBars.Quickbars.ToList().IndexOf(win);
        return bar < 0 ? null : ClientBars.RenderQuickbar(ctx, bar, page);
    }
}
