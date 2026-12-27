using System.Runtime.CompilerServices;
using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using static DaocUiForge.Core.Render.RenderMath;

namespace DaocUiForge.Core.Render;

/// <summary>
/// The Eden client's four quickbars in the options window. At run time, and only
/// in a window of exactly this layout, the three switches give way to four, each
/// with a list for its key, and one for paging with Shift. Everything below
/// moves down and the window grows by as much.
/// </summary>
public static class FourthQuickbar
{
    internal const int Added = 52;

    private const int Row = 485, RowEnd = 497;

    private static readonly (string Id, string X, string Label, string Width)[] Switches =
    {
        ("1017", "170", "One", "35"), ("1018", "215", "Two (Alt)", "70"), ("1019", "290", "Three (Ctrl)", "70"),
    };

    /// <summary>
    /// The added controls, measured against the running game. They hang below an
    /// element of their own, so the client data finds them by window and id.
    /// </summary>
    private static readonly XElement Controls = XElement.Parse($"""
        <Added><Name>options_window</Name>
          {Box("shiftpaging", 218, 485, "Shift paging", 80)}
          {Box("quickbar1", 22, 507, "1", 15)}{List("key1", 52, 503)}
          {Box("quickbar2", 201, 507, "2", 15)}{List("key2", 231, 503)}
          {Box("quickbar3", 22, 531, "3", 15)}{List("key3", 52, 527)}
          {Box("quickbar4", 201, 531, "4", 15)}{List("key4", 231, 527)}
        </Added>
        """);

    private static readonly ConditionalWeakTable<XElement, XElement> Extra = new();

    private static string Box(string id, int x, int y, string label, int width) =>
        $"<CheckBoxDef><ControlId>{id}</ControlId><Position><X>{x}</X><Y>{y}</Y></Position><TemplateName>generic_check</TemplateName><Data>{label}</Data><LabelWidth>{width}</LabelWidth></CheckBoxDef>";

    private static string List(string id, int x, int y) =>
        $"<ComboBoxDef><ControlId>{id}</ControlId><Position><X>{x}</X><Y>{y}</Y></Position><TemplateName>options_combobox</TemplateName></ComboBoxDef>";

    /// <summary>Does the options window have the layout the client extends?</summary>
    public static bool Fits(XElement window) =>
        WindowEvents.Normalize(Xml.NameOf(window)) == "options"
        && Xml.Tx(window, "Width") == "390" && Xml.Tx(window, "Height") == "600"
        && Switches.All(s => Switch(window, s.Id) is { } box
            && Xml.Tx(Xml.Sub(box, "Position"), "X") == s.X && Xml.Tx(Xml.Sub(box, "Position"), "Y") == Row.ToString()
            && Xml.Tx(box, "TemplateName") == "generic_check"
            && Xml.Tx(box, "Data") == s.Label && Xml.Tx(box, "LabelWidth") == s.Width);

    private static XElement? Switch(XElement window, string id) =>
        window.Elements("CheckBoxDef").FirstOrDefault(e => Xml.Tx(e, "ControlId") == id);

    /// <summary>Swap the switches of the package for the client's, the same ones every time so that they keep their state.</summary>
    internal static void Apply(XElement window, List<XElement> kids)
    {
        foreach (var s in Switches) kids.Remove(Switch(window, s.Id)!);
        kids.AddRange(Extra.GetValue(window, _ => new XElement(Controls)).Elements().Skip(1));
    }

    /// <summary>The check boxes of an options window that show and hide a quickbar, with the id of the bar.</summary>
    public static IEnumerable<(XElement Box, string Bar)> BarSwitches(XElement window)
    {
        if (WindowEvents.Normalize(Xml.NameOf(window)) != "options") yield break;
        var boxes = Fits(window)
            ? Extra.GetValue(window, _ => new XElement(Controls)).Elements("CheckBoxDef").Skip(1)
            : Switches.Select(s => Switch(window, s.Id));
        foreach (var (box, bar) in boxes.Zip(ClientBars.Quickbars))
            if (box is not null) yield return (box, bar.Id);
    }

    /// <summary>Is this one of the client's own controls, which no file contains?</summary>
    public static bool IsAdded(XElement def) => def.Parent?.Name.LocalName == "Added";

    /// <summary>
    /// The rows of an open list. A key another bar has says so: choosing it swaps the
    /// two. "None" can be had by every bar.
    /// </summary>
    public static IReadOnlyList<string> Rows(XElement combo, IReadOnlyList<string> items, RenderOptions options) =>
        !IsAdded(combo) ? items : items.Select((item, i) =>
            Owner(combo, items, i, options) is { } other ? $"{item} (swap {Xml.Tx(other, "ControlId")[^1]})" : item).ToArray();

    /// <summary>Choose a row of a list. The bar that had the key gets the old one of this bar.</summary>
    public static void Pick(XElement combo, int row, RenderOptions options)
    {
        if (IsAdded(combo) && ClientData.ChoicesOf(combo, 0) is { } choices
            && Owner(combo, choices.Items, row, options) is { } other)
            options.Picked[other] = options.Picked.GetValueOrDefault(combo, choices.Default);
        options.Picked[combo] = row;
    }

    private static XElement? Owner(XElement combo, IReadOnlyList<string> items, int row, RenderOptions options) =>
        row == items.Count - 1 ? null : combo.Parent!.Elements("ComboBoxDef").FirstOrDefault(e => e != combo
            && options.Picked.GetValueOrDefault(e, ClientData.ChoicesOf(e, 0)!.Default) == row);

    /// <summary>How far the client moves an element down.</summary>
    internal static int Shift(XElement def)
    {
        if (IsAdded(def) || Pt(def, "Position") is not { } p || p.Y < RowEnd) return 0;
        var align = Xml.Sub(def, "Alignment");
        return Xml.Tx(align, "OffsetBottom") == "true" || Xml.Tx(align, "Bottom") == "true" ? 0 : Added;
    }
}
