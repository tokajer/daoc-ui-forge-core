using System.Xml.Linq;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using SkiaSharp;

namespace DaocUiForge.Core.Render;

/// <summary>
/// The inventory page of the character window. The client builds it itself from
/// <c>oldstyle/pperdoll.bmp</c>; no XML describes it, so it can be looked at in the
/// game view but not edited there.
/// </summary>
public static class Inventory
{
    private const string Picture = "oldstyle/pperdoll.bmp", Sacks = "oldstyle/sacks.bmp";

    /// <summary>The strip at the top of the picture that lies under the character index.</summary>
    private const int Top = 28;

    /// <summary>Stands for the page wherever a window of the package would. Not part of any package.</summary>
    public static WindowDef Window { get; } = Create();

    private static WindowDef Create()
    {
        const string id = "stats_inventory_window";
        var doc = XDocument.Parse(
            $"<WindowTemplate><Name>{id}</Name><Width>192</Width><Height>420</Height></WindowTemplate>");
        return new WindowDef { Id = id, Name = id, File = "", Doc = doc, Node = doc.Root! };
    }

    /// <summary>Does the package or the game folder have the picture?</summary>
    public static bool Available(Package pkg) =>
        FileResolver.Find(pkg.Files, Picture) is not null || GameFolder.Find(pkg, Picture) is not null;

    public static SKBitmap Render(RenderContext ctx)
    {
        var bmp = new SKBitmap(new SKImageInfo(192, 448 - Top, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(0, -Top);

        // Pure green is a hole: the figure stands behind the page.
        if (ctx.Textures.Load(Picture) is { } page)
        {
            using var keyed = new SKBitmap(new SKImageInfo(page.Width, page.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            for (int y = 0; y < page.Height; y++)
            for (int x = 0; x < page.Width; x++)
            {
                var c = page.GetPixel(x, y);
                keyed.SetPixel(x, y, c is { Red: 0, Green: 255, Blue: 0 } ? SKColors.Transparent : c.WithAlpha(230));
            }
            canvas.DrawBitmap(keyed, 0, 0);
        }
        if (ctx.Textures.Load(Sacks) is { } sacks)
            canvas.DrawBitmap(sacks, new SKRect(0, 0, 15, 14), SKRect.Create(172, 288, 15, 14));

        void Text(string text, float x, float y, bool right = false)
        {
            const string font = "myriadpro-semibold10";
            if (right) x -= TextDrawer.ClientWidth(ctx.Fonts, font, text);
            TextDrawer.DrawClientLine(canvas, ctx.Fonts, font, text, x, y, SKColors.White);
        }

        string Value(string adapter) => SampleData.For(adapter, 0, ctx.Reference) ?? "";
        if (!ctx.Options.ShowSampleData) return bmp;

        Text($"Enc: {Value("cur_encumberance")}/{Value("max_encumberance")}", 44, 214);
        Text("Personal Bind Recall Stone", 29, 280);

        // The merchant shows the same purse, with a letter in front.
        var coins = new[]
        {
            ("merchant_platinum", 40, 419, new SKColor(0xD8, 0xDC, 0xE0)), ("merchant_gold", 82, 419, new SKColor(0xE0, 0xA8, 0x40)),
            ("merchant_silver", 123, 419, new SKColor(0xB0, 0xBC, 0xC8)), ("merchant_copper", 164, 419, new SKColor(0xC8, 0x78, 0x50)),
            ("merchant_mithril", 164, 434, new SKColor(0x90, 0xD8, 0xD0)),
        };
        foreach (var (adapter, x, y, color) in coins)
        {
            Text(Value(adapter).Split(':')[^1], x, y, right: true);
            using var paint = new SKPaint { Color = color, IsAntialias = true };
            canvas.DrawOval(x + 8, y + 6, 4.5f, 2.5f, paint);
        }
        return bmp;
    }
}
