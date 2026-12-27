using System.Runtime.CompilerServices;
using System.Xml.Linq;
using DaocUiForge.Core.Model;
using static DaocUiForge.Core.Render.RenderMath;

namespace DaocUiForge.Core.Render;

/// <summary>
/// The Eden client's switch for a fourth quickbar in the options window. It is
/// added at run time, and only to a window of exactly this layout: everything
/// below the three switches moves down and the window grows by as much.
/// </summary>
public static class FourthQuickbar
{
    internal const int Added = 52;

    private const int Row = 485, RowEnd = 497;

    private static readonly (string Id, string X, string Label, string Width)[] Switches =
    {
        ("1017", "170", "One", "35"), ("1018", "215", "Two (Alt)", "70"), ("1019", "290", "Three (Ctrl)", "70"),
    };

    private static readonly ConditionalWeakTable<XElement, XElement> Extra = new();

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

    /// <summary>The additional switch, the same one every time so that it keeps its tick.</summary>
    internal static XElement SwitchFor(XElement window) => Extra.GetValue(window, w =>
    {
        var box = new XElement(Switch(w, "1017")!);
        box.Element("ControlId")!.Value = "";
        box.Element("Position")!.Element("Y")!.Value = (Row + 21).ToString();
        box.Element("Data")!.Value = "Four";
        return box;
    });

    /// <summary>How far the client moves an element down.</summary>
    internal static int Shift(XElement def)
    {
        if (def.Parent is null || Pt(def, "Position") is not { } p || p.Y < RowEnd) return 0;
        var align = Xml.Sub(def, "Alignment");
        return Xml.Tx(align, "OffsetBottom") == "true" || Xml.Tx(align, "Bottom") == "true" ? 0 : Added;
    }
}
