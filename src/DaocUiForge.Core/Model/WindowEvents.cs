using System.Xml.Linq;
using DaocUiForge.Core.Editing;

namespace DaocUiForge.Core.Model;

/// <summary>
/// Which window a click opens. The client has this wired up in code: a button
/// says <c>ToggleQuiver</c> and nothing in the package says which file that is.
/// Most names lead there by themselves once prefix, underscores and "window"
/// are gone; the rest is the table below.
/// </summary>
public static class WindowEvents
{
    internal static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["journal"] = "newquestjournal",
        ["keyboardconfig"] = "keyconfig",
        ["performancemeter"] = "performance",
        ["warmap"] = "realmwaralb",
        ["warmapkey"] = "realmwarkey",
        ["warmapupdatebonuses"] = "realmbonuses",
        ["floatlevelxp"] = "floatlevelexp",
        ["floatchampxp"] = "floatchampexp",
        ["floatrealmxp"] = "floatrealmexp",
        ["friends"] = "minifriends",
        ["statsskills"] = "statsspecabil",
        ["statsstyles"] = "statscombat",
        // These three print their answer into the info window.
        ["bonuses"] = "info",
        ["realm"] = "info",
        ["relic"] = "info",
    };

    /// <summary>
    /// The icons of the character window's index carry no event; the client
    /// knows them by <c>&lt;ControlId&gt;</c>.
    /// </summary>
    private static readonly Dictionary<string, string> IndexTabs = new(StringComparer.Ordinal)
    {
        ["1000"] = "statsattributes",
        ["1001"] = "statsinventory",
        ["1002"] = "statsspecabil",
        ["1003"] = "statscombat",
        ["1004"] = "statsspells",
        ["1005"] = "statsgroup",
    };

    /// <summary>The window a click on this element shows or hides, or null.</summary>
    public static WindowDef? Target(Package pkg, XElement def)
    {
        string ev = XmlEdit.EventOf(def), key = Normalize(ev);
        if (key.Length == 0)
        {
            if (Normalize(Xml.NameOf(def.Parent)) != "statsindex"
                || !IndexTabs.TryGetValue(Xml.Tx(def, "ControlId"), out key!)) return null;
        }

        if (Aliases.TryGetValue(key, out string? alias)) key = alias;
        var target = pkg.Windows.FirstOrDefault(w => Normalize(w.Id) == key);
        if (key == "statsinventory" && Render.Inventory.Available(pkg)) target ??= Render.Inventory.Window;

        // "Train" inside the train window trains; it does not close it.
        bool own = target is not null && ReferenceEquals(target.Node, def.Parent);
        return own && !ev.StartsWith("Toggle", StringComparison.OrdinalIgnoreCase) ? null : target;
    }

    /// <summary>One of the pages of the war map, of which only one is open.</summary>
    public static bool IsWarMap(string windowId) => Reference.ClientData.IsWarMap(windowId);

    /// <summary>
    /// The page a realm button of the war map leads to: Hibernia, Midgard,
    /// Albion and Agramon by control id. Null for every other element.
    /// </summary>
    public static WindowDef? WarMapPage(Package pkg, XElement def)
    {
        if (def.Name.LocalName != "CheckBoxDef" || !IsWarMap(Xml.NameOf(def.Parent))) return null;
        string? page = Xml.Tx(def, "ControlId") switch
        {
            "2000" => "realmwarhib", "2001" => "realmwarmid", "2002" => "realmwaralb", "2003" => "realmwaragramon",
            _ => null,
        };
        return page is null ? null : pkg.Windows.FirstOrDefault(w => Normalize(w.Id) == page);
    }

    /// <summary>One of the pages below the character index, of which only one is open.</summary>
    public static bool IsStatsPage(string windowId) => IndexTabs.ContainsValue(Normalize(windowId));

    /// <summary>Does the click close the window the element is in?</summary>
    public static bool Closes(XElement def) =>
        def.Name.LocalName is "ButtonDef" or "HorizontalResizeButtonDef"
        && Xml.Tx(def, "Label").ToLowerInvariant() is "ok" or "cancel" or "close" or "accept" or "decline";

    internal static string Normalize(string name)
    {
        string s = name.Trim().ToLowerInvariant().Replace("_", "");
        if (s.StartsWith("toggle", StringComparison.Ordinal)) s = s[6..];
        else if (s.StartsWith("show", StringComparison.Ordinal)) s = s[4..];
        return s.EndsWith("window", StringComparison.Ordinal) ? s[..^6] : s;
    }
}
