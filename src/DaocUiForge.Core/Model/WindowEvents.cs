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
        ["hibwarmap"] = "realmwarhib",
        ["midwarmap"] = "realmwarmid",
        ["albwarmap"] = "realmwaralb",
        ["agramonwarmap"] = "realmwaragramon",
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

    /// <summary>Buttons without an event, likewise known by window and control id.</summary>
    private static readonly Dictionary<string, string> Buttons = new(StringComparer.Ordinal)
    {
        ["statsattributes/1000"] = "command",
        ["statsattributes/1001"] = "options",
        ["statsattributes/1028"] = "title",
        ["statsgroup/1002"] = "minigroup",
        ["statsgroup/1005"] = "groupbuffs",
        ["statsgroup/1006"] = "casualgroupfinder",
        ["statsgroup/1007"] = "groupoptions",
    };

    /// <summary>The window a click on this element shows or hides, or null.</summary>
    public static WindowDef? Target(Package pkg, XElement def)
    {
        string ev = XmlEdit.EventOf(def), key = Normalize(ev);
        if (key.Length == 0)
        {
            string window = Normalize(Xml.NameOf(def.Parent)), id = Xml.Tx(def, "ControlId");
            if (!(window == "statsindex" ? IndexTabs.TryGetValue(id, out key!)
                : Buttons.TryGetValue($"{window}/{id}", out key!))) return null;
        }

        // A window of its own, unlike "Bonuses", which prints into the info window.
        if (ev.Equals("ToggleBonuses", StringComparison.OrdinalIgnoreCase)) key = "realmbonuses";
        if (Aliases.TryGetValue(key, out string? alias)) key = alias;
        var target = pkg.Windows.FirstOrDefault(w => Normalize(w.Id) == key);
        if (key == "statsinventory" && Render.Inventory.Available(pkg)) target ??= Render.Inventory.Window;

        // "Train" inside the train window trains; it does not close it.
        bool own = target is not null && ReferenceEquals(target.Node, def.Parent);
        return own && !ev.StartsWith("Toggle", StringComparison.OrdinalIgnoreCase) ? null : target;
    }

    /// <summary>
    /// The command behind a button that prints into the info window, or null. Each takes
    /// the place of what stands there; none of them closes the window.
    /// </summary>
    public static string? InfoCommand(XElement def) =>
        XmlEdit.EventOf(def).ToLowerInvariant() is "bonuses" or "realm" or "relic" ? XmlEdit.EventOf(def).ToLowerInvariant() : null;

    /// <summary>The window an event shows or hides, or null.</summary>
    public static WindowDef? Target(Package pkg, string ev) =>
        Target(pkg, new XElement("ButtonDef", new XElement("OnClickEvent",
            ev.StartsWith("HideCustom", StringComparison.OrdinalIgnoreCase) ? ev[4..] : ev)));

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

    /// <summary>
    /// The window the client uses instead of this one, or null. Packages still carry
    /// these two; the client has no window of that name any more.
    /// </summary>
    public static string? ReplacedBy(string windowId) => windowId.ToLowerInvariant() switch
    {
        "train" => "training_window",
        "quest" => "new_quest_journal",
        _ => null,
    };

    /// <summary>
    /// The context menu a right click on a window opens. The main tab of the chat
    /// has its own, because it can be neither deleted nor renamed.
    /// </summary>
    public static WindowDef? ContextMenu(Package pkg, XElement window, bool mainChat)
    {
        string name = Xml.Tx(window, "ContextTemplateName");
        if (mainChat && name == "chat_context") name = "main_chat_context";
        if (name.Length == 0) name = "default_context";
        return pkg.Windows.FirstOrDefault(w => w.Id.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The menu that opens beside an entry of a context menu; the client knows them by control id.</summary>
    public static WindowDef? SubMenu(Package pkg, XElement entry)
    {
        string? name = Xml.Tx(entry, "ControlId") switch
        {
            "1000" => "context_window_alpha",
            "1001" => "context_font_alpha",
            "1003" => "context_font_size",
            "1007" => "context_default_channel",
            _ => null,
        };
        return name is null ? null : pkg.Windows.FirstOrDefault(w => w.Id.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    internal static string Normalize(string name)
    {
        string s = name.Trim().ToLowerInvariant().Replace("_", "");
        if (s.StartsWith("toggle", StringComparison.Ordinal)) s = s[6..];
        else if (s.StartsWith("show", StringComparison.Ordinal)) s = s[4..];
        return s.EndsWith("window", StringComparison.Ordinal) ? s[..^6] : s;
    }
}
