using System.Xml.Linq;
using SkiaSharp;

namespace DaocUiForge.Core.Render;

/// <summary>
/// The knobs of the preview. Equivalent to the global switches of the HTML
/// original (<c>showDummy</c>, <c>activeTab</c>, <c>simState</c>, and the
/// "missing templates" and "zones" check boxes).
/// </summary>
public sealed class RenderOptions
{
    /// <summary>Put sample data into empty fields (<c>showDummy</c>).</summary>
    public bool ShowSampleData { get; set; } = true;

    /// <summary>Id of the visible tab; null means the first one there is, empty that none was chosen yet.</summary>
    public string? ActiveTab { get; set; }

    /// <summary>
    /// Simulated status effect of the whole group: 0 none, 1 mez, 2 diz (disease),
    /// 3 poison, 4 nearsight, 7 stun, 8 root. With 0 each member has the one its
    /// <c>group_statusN</c> names in the sample values.
    /// </summary>
    public int SimulatedState { get; set; }

    /// <summary>Mark elements whose template cannot be found.</summary>
    public bool MarkMissing { get; set; } = true;

    /// <summary>Hint at the drag zone of the title area (not a game element!).</summary>
    public bool ShowZones { get; set; }

    /// <summary>
    /// Editor-only hints that the game never draws: the tinted click area of an
    /// InvisibleButtonDef and its &lt;Label&gt;, the hatched stand-in for icons only
    /// the engine knows, the panel stand-in for a list, text area or edit box
    /// without a background, and the frame around an overflowing window. On by
    /// default; a preview that should look like the game turns it off.
    /// </summary>
    public bool ShowEditorHints { get; set; } = true;

    /// <summary>
    /// Draw the client-native tab row of chat-style windows (&lt;TabName&gt; on
    /// the WindowTemplate): from the package's <c>tab_button</c> template, or as
    /// a dashed placeholder when the package has none. On by default because,
    /// unlike the drag zone, it IS visible in the game.
    /// </summary>
    public bool ShowNativeTabs { get; set; } = true;

    /// <summary>
    /// Draw the buttons the client puts on the window frame: close, move and
    /// resize, from the package's <c>window_close</c>, <c>window_move</c> and
    /// <c>resize_*</c> templates.
    /// </summary>
    public bool ShowChrome { get; set; } = true;

    /// <summary>The control under the mouse, drawn in its highlighted state.</summary>
    public XElement? Hovered { get; set; }

    /// <summary>Is the mouse button held on <see cref="Hovered"/>?</summary>
    public bool MouseDown { get; set; }

    /// <summary>Check boxes that were clicked: ticked, or cleared where the client ticks them itself.</summary>
    public HashSet<XElement> Checked { get; } = new();

    /// <summary>Show the four quickbars of the Eden client in the options window, see <see cref="Render.FourthQuickbar"/>.</summary>
    public bool FourthQuickbar { get; set; }

    /// <summary>What was picked in a combo box, by its index. Without an entry the client's default.</summary>
    public Dictionary<XElement, int> Picked { get; } = new();

    /// <summary>Groups of a tree that were clicked, by their index. The first is open to begin with.</summary>
    public HashSet<(XElement Tree, int Group)> Toggled { get; } = new();

    /// <summary>The first visible row of a list that was scrolled.</summary>
    public Dictionary<XElement, int> Scrolled { get; } = new();

    /// <summary>How the player set the window being drawn; null leaves it to the package.</summary>
    public WindowLook? Look { get; set; }

    /// <summary>The alpha of a chat window outside its log, that of its first tab; null takes the one of <see cref="Look"/>.</summary>
    public int? ChatWindowAlpha { get; set; }

    /// <summary>The settings the context menus show: those of the window they were opened on.</summary>
    public WindowLook MenuLook { get; set; } = new();

    /// <summary>Knobs that were moved on a slider without an adapter, between 0 and 1.</summary>
    public Dictionary<XElement, double> Slid { get; } = new();

    /// <summary>Colours picked in the chat settings: the label's control id and the number of the colour.</summary>
    public Dictionary<string, int> ChatColors { get; } = new();

    /// <summary>Has the chat window being drawn the line to type in? In game only the first one has.</summary>
    public bool ChatInput { get; set; } = true;

    /// <summary>What was said since, below the sample lines of the chat. Lines begin with <c>~RRGGBB</c>.</summary>
    public IReadOnlyList<string> ChatLines { get; set; } = Array.Empty<string>();

    /// <summary>The region whose zones the map window lists: 1 Albion, 100 Midgard, 200 Hibernia.</summary>
    public int MapRegion { get; set; } = 1;
}

/// <summary>What the context menu of a window changes. Every chat tab has its own.</summary>
/// <param name="WindowAlpha">Percentage for everything but the text; on a chat only for the log and its tab, see <see cref="RenderOptions.ChatWindowAlpha"/>.</param>
/// <param name="FontSize">Pixels; it only concerns the chat log.</param>
/// <param name="Channel">The entry of the default channel menu.</param>
public sealed record WindowLook(int WindowAlpha = 100, int FontAlpha = 100, int FontSize = 13, string Channel = "None");

/// <summary>One tab of a window (&lt;TabsDef&gt;&lt;Tab&gt;).</summary>
/// <param name="Id">Id from &lt;Id&gt;.</param>
/// <param name="Name">Display name.</param>
public readonly record struct TabInfo(string Id, string Name);

/// <summary>
/// A drawn element together with its place in the resulting image. Replaces
/// the DOM nodes of the original: mouse picking, the element tree and the
/// inspection report all run off this.
/// </summary>
public sealed class RenderedElement
{
    /// <summary>The XML node — the basis for the property editor.</summary>
    public required XElement Def { get; init; }

    /// <summary>Element type, e.g. "ButtonDef".</summary>
    public required string Tag { get; init; }

    /// <summary>Place in image pixels.</summary>
    public SKRect Bounds { get; internal set; }

    /// <summary>
    /// Right edge of what is on screen. Differs from <see cref="Bounds"/> where
    /// the declared box says nothing about the pixels.
    /// </summary>
    public float PaintedRight { get; internal set; }

    /// <summary>The buttons of a &lt;TabsDef&gt;, relative to <see cref="Bounds"/>.</summary>
    public IReadOnlyList<(string Id, SKRect Cell)> TabCells { get; internal set; } =
        Array.Empty<(string, SKRect)>();

    /// <summary>The visible group rows of a tree, relative to <see cref="Bounds"/>.</summary>
    public IReadOnlyList<(int Group, SKRect Cell)> Groups { get; internal set; } =
        Array.Empty<(int, SKRect)>();

    /// <summary>How many rows of a list are outside its box: as far as it can be scrolled.</summary>
    public int HiddenRows { get; internal set; }

    /// <summary>Which group of a tree is at this place in the image, or null.</summary>
    public int? GroupAt(float x, float y)
    {
        foreach (var (group, cell) in Groups)
            if (cell.Contains(x - Bounds.Left, y - Bounds.Top)) return group;
        return null;
    }

    /// <summary>Which tab button is at this place in the image, or null.</summary>
    public string? TabAt(float x, float y)
    {
        foreach (var (id, cell) in TabCells)
            if (cell.Contains(x - Bounds.Left, y - Bounds.Top)) return id;
        return null;
    }

    /// <summary>Drawn? Hidden effect icons report false.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Name of the template that could not be found, else null.</summary>
    public string? MissingTemplate { get; init; }

    /// <summary>
    /// Textures that are declared but not in the package — the usual case
    /// being a reference into the game folder (atlantis/…).
    /// </summary>
    public IReadOnlyList<string> MissingTextures { get; init; } = Array.Empty<string>();
}
