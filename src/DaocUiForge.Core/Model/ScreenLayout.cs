using System.Globalization;
using DaocUiForge.Core.Render;

namespace DaocUiForge.Core.Model;

/// <summary>
/// Where the game view puts the windows and which of them are open. The
/// reference is one <c>[Panels]</c> block as the client writes it for a character
/// (<c>Reference/layout.ini</c>); the section name carries its screen size. The
/// meaning of the fields is measured by loading that block into the client.
/// </summary>
public static class ScreenLayout
{
    /// <summary>One window of the block.</summary>
    /// <param name="Size">Set for a window the player has resized.</param>
    /// <param name="Tabs">The chat tabs sharing this window, empty for all others.</param>
    /// <param name="Looks">The transparencies, and for chat tabs the font size, one entry for each tab.</param>
    public sealed record Place(string WindowId, int X, int Y, bool Open,
        (int W, int H)? Size, IReadOnlyList<string> Tabs, IReadOnlyList<WindowLook>? Looks = null);

    /// <summary>Panel names that do not lead to their window by themselves.</summary>
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["miniconc"] = "concentration",
        ["timedisplay"] = "clock",
        ["lagmeter"] = "performance",
        ["charinfo"] = "summary",
        ["channelpicker"] = "channel",
        ["tradetimer"] = "timer",
        ["bank"] = "vault",
        ["npctalk"] = "interact",
        ["questlog"] = "newquestjournal",
        ["optionsdialog"] = "options",
        ["infopage"] = "info",
        ["subclass"] = "daocsubclass",
        ["groupfinder"] = "lookingforgroup",
        ["groupsettings"] = "groupoptions",
    };

    /// <summary>
    /// Behind the position most panels have "open", then the transparencies, then
    /// the size. For these "open" stands elsewhere.
    /// </summary>
    private static int OpenField(string key) => key switch
    {
        "compass" => 3,
        "groupbuffs" or "casualgroupfinder" or "bazaarquery" or "groupsettings"
            or "map" or "quiver" => 4,
        _ => key.StartsWith("custom", StringComparison.Ordinal) ? 4 : 2,
    };

    private static readonly HashSet<string> Sized = new(StringComparer.Ordinal)
    {
        "miniconc", "minifriends", "bank", "npctalk", "questlog", "infopage", "subclass",
    };

    /// <summary>The page below the character index, by the number stored for it.</summary>
    private static readonly string[] StatsPages =
        { "statsattributes", "statsinventory", "statsspecabil", "statscombat", "statsspells", "statsgroup" };

    /// <summary>The reference arrangement on a screen of the given size.</summary>
    public static IReadOnlyList<Place> Default(Package pkg, int screenW, int screenH)
    {
        using var s = typeof(ScreenLayout).Assembly.GetManifestResourceStream("DaocUiForge.Core.Reference.layout.ini")!;
        using var reader = new StreamReader(s);
        return Parse(pkg, reader.ReadToEnd(), screenW, screenH);
    }

    public static IReadOnlyList<Place> Parse(Package pkg, string ini, int screenW, int screenH)
    {
        var lines = ini.Split('\n').Select(l => l.Trim()).ToList();
        var wh = lines[0].Trim('[', ']')["Panels-".Length..].Split('x');
        (int W, int H) from = (Int(wh, 0)!.Value, Int(wh, 1)!.Value);
        var panels = lines.Skip(1).Select(l => l.Split('=')).Where(p => p.Length == 2)
            .Select(p => (Name: p[0], V: p[1].Split(','))).ToList();

        var windows = new Dictionary<string, WindowDef>(StringComparer.Ordinal);
        foreach (var w in pkg.Windows) windows.TryAdd(WindowEvents.Normalize(w.Id), w);
        if (Inventory.Available(pkg)) windows.TryAdd("statsinventory", Inventory.Window);

        foreach (var w in ClientBars.Quickbars) windows.TryAdd(w.Id, w);

        var places = new List<Place>();
        void Add(string key, int x, int y, bool open, (int W, int H)? size, WindowLook? look = null)
        {
            if (!windows.TryGetValue(key, out var win)) return;
            if (size is { } s) size = Resized(win, s);
            var (w, h) = size ?? Declared(win);
            places.Add(new Place(win.Id,
                Across(x, w, from.W, screenW), Down(y, h, from.H, screenH), open, size,
                Array.Empty<string>(), look is null ? null : new[] { look }));
        }

        places.AddRange(Chats(panels, windows, from, screenW, screenH));

        foreach (var (name, v) in panels)
        {
            string key = WindowEvents.Normalize(name);
            if (key == "stats" && Int(v, 0) is { } sx && Int(v, 1) is { } sy)
            {
                bool open = Int(v, 2) == 1;
                Add("statsindex", sx, sy, open, null, Look(v, 18, 19));
                int below = windows.TryGetValue("statsindex", out var index) ? Declared(index).H : 0;
                for (int i = 0; i < StatsPages.Length; i++)
                    Add(StatsPages[i], sx, sy + below, open && Int(v, 3) == i, null, Look(v, 4 + i, 12 + i));
                continue;
            }

            // At 15,5 the client shows the effects there, and nowhere else was measured.
            if (key == "spelleffect")
            {
                places.Add(new Place(ClientBars.Effects.Id, 373, 0, true, null, Array.Empty<string>()));
                continue;
            }

            // Help alone starts with a flag of its own, and it is not "open".
            int at = key == "help" ? 1 : 0;
            if (Int(v, at) is not { } x || Int(v, at + 1) is not { } y) continue;

            string window = Names.GetValueOrDefault(key) ?? WindowEvents.Aliases.GetValueOrDefault(key) ?? key;
            int sizeAt = key == "quiver" ? 5 : 4;
            var size = (key == "quiver" || Sized.Contains(key)) && Int(v, sizeAt) is { } w && Int(v, sizeAt + 1) is { } h
                ? (w, h) : ((int, int)?)null;
            var look = key switch
            {
                "help" => Look(v, 5, 6),
                "compass" or "lagmeter" => null,
                _ => OpenField(key) == 4 ? Look(v, 2, 3) : Look(v, 3, Sized.Contains(key) ? 6 : 4),
            };
            Add(window, x, y, at == 0 && Int(v, OpenField(key)) == 1, size, look);
        }

        return places;
    }

    /// <summary>
    /// Chat windows: name, place and size, two transparencies, the font size, and
    /// whether it is a window of its own. One that is not is a tab of the window
    /// at the same place.
    /// </summary>
    private static IEnumerable<Place> Chats(List<(string Name, string[] V)> panels,
        Dictionary<string, WindowDef> windows, (int W, int H) from, int screenW, int screenH)
    {
        if (!windows.TryGetValue("chat", out var win)) return Array.Empty<Place>();

        double sx = (double)screenW / from.W, sy = (double)screenH / from.H;
        return panels
            .Where(p => p.Name.StartsWith("ChatWindow", StringComparison.OrdinalIgnoreCase)
                        && Enumerable.Range(1, 4).All(i => Int(p.V, i) is not null))
            .GroupBy(p => (X: Int(p.V, 1)!.Value, Y: Int(p.V, 2)!.Value, W: Int(p.V, 3)!.Value, H: Int(p.V, 4)!.Value))
            .Where(g => g.Any(p => Int(p.V, 8) == 1))
            .Select(g =>
            {
                // Edges rather than sizes are scaled: stacked chats stay flush.
                int x = (int)Math.Round(g.Key.X * sx), y = (int)Math.Round(g.Key.Y * sy);
                int right = (int)Math.Round((g.Key.X + g.Key.W) * sx), bottom = (int)Math.Round((g.Key.Y + g.Key.H) * sy);
                return new Place(win.Id, x, y, true, (right - x, bottom - y), g.Select(p => p.V[0]).ToList(),
                    g.Select(p => new WindowLook(Int(p.V, 5) ?? 100, Int(p.V, 6) ?? 100, Int(p.V, 7) ?? 13)).ToList());
            })
            .ToList();
    }

    /// <summary>The transparencies of a panel, null when it has none.</summary>
    private static WindowLook? Look(string[] v, int window, int font)
    {
        int At(int i) => Int(v, i) is > 0 and < 100 and var alpha ? alpha : 100;
        var look = new WindowLook(At(window), At(font));
        return look == new WindowLook() ? null : look;
    }

    private static (int W, int H) Declared(WindowDef win) => (
        (int)RenderMath.Num(Xml.Tx(win.Node, "Width"), 300), (int)RenderMath.Num(Xml.Tx(win.Node, "Height"), 200));

    /// <summary>Only the axes the window can be resized on follow the file.</summary>
    private static (int W, int H)? Resized(WindowDef win, (int W, int H) to)
    {
        bool Can(string axis) => RenderMath.Num(Xml.Tx(win.Node, "Resizeable" + axis)) > 0
                                 || RenderMath.Num(Xml.Tx(win.Node, "ResizeableTwoWay" + axis)) > 0;
        var (w, h) = Declared(win);
        var size = (Can("Width") && to.W > 0 ? to.W : w, Can("Height") && to.H > 0 ? to.H : h);
        return size == (w, h) ? null : size;
    }

    /// <summary>
    /// Another screen width: what sits at a side keeps its distance to it, the
    /// group in the middle stays together around the middle.
    /// </summary>
    private static int Across(int x, int w, int from, int to)
    {
        double mid = x + w / 2.0;
        int moved = from == to || mid < from * 0.2 ? x : mid > from * 0.85 ? x + to - from : x + (to - from) / 2;
        return Math.Clamp(moved, 0, Math.Max(0, to - w));
    }

    private static int Down(int y, int h, int from, int to)
    {
        double mid = y + h / 2.0;
        int moved = from == to || mid < from / 3.0 ? y : mid > from / 2.0 ? y + to - from : y + (to - from) / 2;
        return Math.Clamp(moved, 0, Math.Max(0, to - h));
    }

    private static int? Int(string[] v, int i) =>
        i < v.Length && int.TryParse(v[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
            ? n : null;
}
