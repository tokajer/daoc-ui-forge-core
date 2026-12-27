using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using DaocUiForge.Core.Model;

namespace DaocUiForge.Core.Reference;

/// <summary>
/// What the client adds to a window at run time and the XML does not say: where
/// the keeps of the war map stand, what the drop-down lists offer, which maps
/// there are, and the texts of the tooltips.
/// </summary>
public static class ClientData
{
    /// <summary>A symbol of the war map: its centre on a map tile, and its sprite level.</summary>
    public sealed record Spot(string Tile, double X, double Y, int Level);

    /// <summary>What a combo box offers, and what the client selects at first.</summary>
    public sealed record Choices(int Default, IReadOnlyList<string> Items);

    /// <summary>An entry of the map's zone list and the picture that goes with it.</summary>
    public sealed record MapEntry(string Name, string Picture);

    /// <summary>War map window, then control id.</summary>
    private static readonly Dictionary<string, Dictionary<string, Spot>> WarMap = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Choices> Options = new();
    private static readonly Dictionary<string, MapEntry[]> Maps = new();
    private static readonly Dictionary<string, string> Tooltips, Labels;
    private static readonly HashSet<string> Ticked;
    private static readonly string[] Emotes;
    private static readonly Dictionary<string, int> ChatColors;

    static ClientData()
    {
        using var s = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("DaocUiForge.Core.Reference.client.json")!;
        using var doc = JsonDocument.Parse(s);
        var root = doc.RootElement;

        foreach (var window in root.GetProperty("warmap").EnumerateObject())
            WarMap[window.Name] = window.Value.EnumerateObject().ToDictionary(p => p.Name,
                p => new Spot(p.Value[0].ToString(), p.Value[1].GetDouble(), p.Value[2].GetDouble(), p.Value[3].GetInt32()));
        foreach (var p in root.GetProperty("options").EnumerateObject())
            Options[p.Name] = new Choices(p.Value.GetProperty("default").GetInt32(),
                p.Value.GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToArray());
        foreach (var p in root.GetProperty("maps").EnumerateObject())
            Maps[p.Name] = p.Value.EnumerateArray()
                .Select(e => new MapEntry(e[0].GetString()!, e[1].GetString()!)).ToArray();
        Labels = root.GetProperty("labels").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
        Ticked = root.GetProperty("ticked").EnumerateArray().Select(e => e.GetString()!).ToHashSet();
        ChatColors = root.GetProperty("chatcolors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        Emotes = root.GetProperty("emotes").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Tooltips = root.GetProperty("tooltips").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    public static bool IsWarMap(string windowId) => WarMap.ContainsKey(windowId);

    /// <summary>
    /// Where the client puts a symbol of the war map. The click areas have the
    /// symbol's id plus 2000.
    /// </summary>
    public static Spot? WarMapSpot(string windowId, string controlId)
    {
        if (!WarMap.TryGetValue(windowId, out var spots)) return null;
        if (spots.TryGetValue(controlId, out var spot)) return spot;
        return int.TryParse(controlId, out int id) ? spots.GetValueOrDefault((id - 2000).ToString()) : null;
    }

    /// <summary>
    /// The control ids of the war map the client moves about: destinations, sieges,
    /// towers, keeps, gates, battles, scouts, the player and the click areas.
    /// </summary>
    public static bool IsWarMapSymbol(string controlId) =>
        int.TryParse(controlId, out int id) && id is >= 1100 and < 2000 or 2013 or >= 3300 and < 3500;

    /// <summary>The entries of the map window's zone list.</summary>
    public static IReadOnlyList<MapEntry> MapsOf(int region) =>
        Maps.TryGetValue(region.ToString(), out var maps) ? maps : Maps["1"];

    /// <summary>What a combo box offers in game, or null where the client leaves it empty.</summary>
    public static Choices? ChoicesOf(XElement combo, int mapRegion)
    {
        string window = WindowEvents.Normalize(Xml.NameOf(combo.Parent)), id = Xml.Tx(combo, "ControlId");
        return window switch
        {
            "options" => Options.GetValueOrDefault(id),
            "map" when id == "1001" => new Choices(0, MapsOf(mapRegion).Select(m => m.Name).ToArray()),
            _ => null,
        };
    }

    /// <summary>
    /// The colour a kind of message has in the chat settings, as the number of its
    /// <c>index_color</c>; by the control id of its label there. Null for anything else.
    /// </summary>
    public static int? ChatColor(string windowId, string controlId) =>
        WindowEvents.Normalize(windowId) == "chatconfig" && ChatColors.TryGetValue(controlId, out int color) ? color : null;

    /// <summary>What a button of the emoticon window makes the chat say, or null for the riders' ones.</summary>
    public static string? EmoteOf(XElement button) => Emote(button) is { } i ? Emotes.ElementAtOrDefault(i) : null;

    /// <summary>The last row of the emoticons is for riders: dark and without effect on foot.</summary>
    public static bool IsRiderEmote(XElement button) => Emote(button) >= Emotes.Length;

    private static int? Emote(XElement button) =>
        WindowEvents.Normalize(Xml.NameOf(button.Parent)) == "emoticon"
        && int.TryParse(Xml.Tx(button, "ControlId"), out int id) && id >= 1000 ? id - 1000 : null;

    /// <summary>What the client writes into a label that names no adapter, found by control id or by its text.</summary>
    public static string? LabelOf(XElement def)
    {
        string window = WindowEvents.Normalize(Xml.NameOf(def.Parent)) + "/";
        return Labels.GetValueOrDefault(window + Xml.Tx(def, "ControlId"))
            ?? Labels.GetValueOrDefault(window + Xml.Tx(def, "Data"));
    }

    /// <summary>Is this check box ticked, or this button pressed, before the player touches it?</summary>
    public static bool IsTicked(XElement box) => box.Name.LocalName is "CheckBoxDef" or "ButtonDef"
        && Ticked.Contains(WindowEvents.Normalize(Xml.NameOf(box.Parent)) + "/" + Xml.Tx(box, "ControlId"));

    /// <summary>The attributes and resistances by tooltip id, with their adapters.</summary>
    private static readonly (string Name, string Adapter)[] Values =
    {
        ("Strength", "stats_strength"), ("Dexterity", "stats_dexterity"),
        ("Constitution", "stats_constitution"), ("Quickness", "stats_quickness"),
        ("Intelligence", "stats_intelligence"), ("Piety", "stats_piety"),
        ("Empathy", "stats_empathy"), ("Charisma", "stats_charisma"),
        ("Crush", "stats_crush"), ("Slash", "stats_slash"), ("Thrust", "stats_thrust"), ("Heat", "stats_heat"), ("Cold", "stats_cold"),
        ("Matter", "stats_matter"), ("Body", "stats_body"), ("Spirit", "stats_spirit"), ("Energy", "stats_energy"),
    };

    /// <summary>Does this tooltip explain a value of the character, rather than name a button?</summary>
    public static bool IsValueTooltip(string id) => int.TryParse(id, out int n) && n >= 1 && n <= Values.Length;

    /// <summary>
    /// The lines of a tooltip, each split into its number and its words. Empty
    /// when the client shows none.
    /// </summary>
    /// <param name="buffOf">What spells add to a value. The client names that in a line of its own.</param>
    /// <param name="bonusOf">What items (with their cap) and realm abilities add.</param>
    public static IReadOnlyList<(string Number, string Words)> TooltipLines(string id, Func<string, string> valueOf,
        Func<string, int>? buffOf = null, Func<string, (int Item, int Cap, int Realm)>? bonusOf = null)
    {
        if (IsValueTooltip(id))
        {
            int n = int.Parse(id);
            var (name, adapter) = Values[n - 1];
            string value = valueOf(adapter);
            if (n <= 8 && int.TryParse(value, out int total))
            {
                int buff = buffOf?.Invoke(adapter) ?? 0;
                var (item, cap, realm) = bonusOf?.Invoke(adapter) ?? default;
                var lines = new List<(string, string)>
                {
                    (value, $" {name} Total"), ($"{total - buff - item - realm}", " Base"),
                };
                if (item != 0) lines.Add(($"+{item}/{cap}", " Item Bonus"));
                if (realm != 0) lines.Add(($"+{realm}", " Realm Ability Bonus"));
                // Two signs in front of what is taken away: the client writes it like that.
                if (buff != 0) lines.Add((buff > 0 ? $"+{buff}" : $"-{buff}", " Buffs/Debuffs"));
                return lines;
            }
            return n <= 8
                ? new[] { (value, $" {name} Total"), (value, " Base") }
                : new[] { ($"{value} / 0%", $" {name} Total"), (value, " Base") };
        }
        return Tooltips.TryGetValue(id, out string? text) ? new[] { ("", text) } : Array.Empty<(string, string)>();
    }
}
