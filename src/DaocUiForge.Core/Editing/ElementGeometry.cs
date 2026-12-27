using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;

namespace DaocUiForge.Core.Editing;

/// <summary>What an element declares about its place.</summary>
public readonly record struct Placement(double X, double Y, double W, double H);

/// <summary>
/// From a movement on screen to the values in the XML. The two differ whenever
/// an element is anchored: with &lt;OffsetRight&gt; a larger X moves it to the
/// left. The rules mirror the ones <see cref="ElementRenderer"/> places by.
/// </summary>
public static class ElementGeometry
{
    public static Placement Read(XElement def)
    {
        var p = Xml.Sub(def, "Position");
        return new Placement(
            RenderMath.Num(Xml.Tx(p, "X")), RenderMath.Num(Xml.Tx(p, "Y")),
            RenderMath.Num(Xml.Tx(def, "Width")), RenderMath.Num(Xml.Tx(def, "Height")));
    }

    /// <summary>
    /// Is the element itself centred in the window? A label of fixed width stays
    /// at its &lt;Position&gt; and centres the text inside &lt;Width&gt;. In game
    /// it is centred only once the window has another size than it declares, and
    /// three windows the client opens in a size of its own from the start.
    /// </summary>
    public static bool CentredInWindow(XElement def, bool resized = false)
    {
        var align = Xml.Sub(def, "Alignment");
        if (!Flag(align, "CenterHorizontally")) return false;
        return def.Name.LocalName is not ("LabelDef" or "ScalarLabelDef")
               || resized || OwnSize.Contains(WindowEvents.Normalize(Xml.NameOf(def.Parent)))
               || RenderMath.Num(Xml.Tx(def, "Width")) == 0;
    }

    private static readonly string[] OwnSize = { "concentration", "minifriends", "quiver" };

    /// <summary>
    /// Move the edges of the element by whole screen pixels, counted from
    /// <paramref name="from"/>. The same amount on all four moves it.
    /// </summary>
    public static void MoveEdges(XElement def, Placement from,
        double left, double top, double right, double bottom)
    {
        var align = Xml.Sub(def, "Alignment");
        bool free = !Flag(align, "TopLeft");
        // A TabsDef lands at twice its <Position>.
        double step = def.Name.LocalName == "TabsDef" ? 0.5 : 1;

        double x = from.X, y = from.Y, grow = 1;
        if (CentredInWindow(def)) grow = 2;
        else if (Flag(align, "OffsetRight") || (free && (Flag(align, "Right") || Flag(align, "EndAligned"))))
            x -= right;
        else x += left * step;

        double growY = 1;
        if (Flag(align, "CenterVertically")) growY = 2;
        else if (Flag(align, "OffsetBottom") || Flag(align, "Bottom")) y -= bottom;
        else y += top * step;

        Set(def, x, "Position", "X");
        Set(def, y, "Position", "Y");
        if (from.W > 0) Set(def, Math.Max(1, from.W + (right - left) * grow), "Width");
        if (from.H > 0) Set(def, Math.Max(1, from.H + (bottom - top) * growY), "Height");
    }

    private static void Set(XElement def, double value, params string[] path)
    {
        XElement? node = def;
        foreach (string tag in path) node = Xml.Sub(node, tag);
        value = RenderMath.JsRound(value);
        if (RenderMath.Num(node?.Value) != value) XmlEdit.SetSub(def, value, path);
    }

    private static bool Flag(XElement? node, string tag) => Xml.Tx(node, tag) == "true";
}
