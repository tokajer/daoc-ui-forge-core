using System.Xml.Linq;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using SkiaSharp;
using static DaocUiForge.Core.Render.RenderMath;

namespace DaocUiForge.Core.Render;

/// <summary>
/// Text elements: labels, lists, trees and text areas. Ported from
/// <c>renderEl</c>, branches <c>LabelDef</c> … <c>ChatControlDef</c>.
/// </summary>
public static partial class ElementRenderer
{
    /// <summary>
    /// Colours of the status effects, measured off
    /// <c>status_effect_icon.tga</c>: mez, diz, poison, nearsight. With a
    /// state simulated the name takes on the matching colour — as in the game,
    /// where <c>group_colorN</c> reflects the effect. Stun and root were measured
    /// in the 1.129b client.
    /// </summary>
    private static readonly Dictionary<int, SKColor> StateColors = new()
    {
        [1] = new(0x00, 0xFF, 0xFF),    // mez
        [2] = new(0xFD, 0x8F, 0x4D),    // diz
        [3] = new(0x9B, 0xFF, 0x85),    // poison
        [4] = new(0xD1, 0x9D, 0xFB),    // nearsight
        [7] = new(0x63, 0x63, 0xFB),    // stun
        [8] = new(0xFF, 0xFF, 0x00),    // root
    };

    /// <summary>
    /// A free-standing text field (original 1585).
    ///
    /// Two quirks: &lt;Height&gt; is a CLIPPING FRAME here, not a
    /// layout size — overlaps with neighbouring elements are normal and not an
    /// error. And DAoC puts the text at the TOP of the box, not centred.
    /// </summary>
    private static void Label(SKCanvas c, ElState s)
    {
        var col = ColorOf(s.Def, "Color", TextDefault);

        /* <ColorAdapter> colours the text at run time — red in the game, say,
           when a group member is dead or carries a status. The fixed <Color>
           is only the starting value. */
        string cad = First(s.Def, "ColorAdapter", "Coloradapter");
        if (s.Opt.ShowSampleData && cad.Length > 0)
        {
            string? hex = RefColor(s.Ctx.Reference.Colors, cad);
            if (hex is not null && TryHex(hex, out var fromAdapter)) col = fromAdapter;

            if (IsGroupColor(cad)
                && StateColors.TryGetValue(StateOf(s, "group_status" + cad["group_color".Length..]), out var effect))
                col = effect;
        }

        /* The text has to be resolved before the height is: without <Height>
           the box is content-sized, and content-sized means every line. */
        string shown = s.Text;
        bool fromSample = false;

        /* With an <Adapter> the engine fills the text at run time, even when
           <Data> is set. Checked against an in-game screenshot 2026-10-08:
           a ScalarLabelDef draws <Data> as a prefix of the value ("R" + 5 =
           "R5", "%" + 15 = "%15" in float_realm_exp_window); a LabelDef draws
           the value instead of <Data> (custom7 shows the member name, not its
           <Data>group0</Data>). */
        string adapter = SampleData.AdapterOf(s.Def);
        bool scalar = s.Tag == "ScalarLabelDef";
        if (s.Opt.ShowSampleData && adapter.Length > 0)
        {
            // A scalar shows the number: realm_rank is "5" among the current
            // values but "R5L6" among the texts, which SampleData prefers.
            string? value = scalar && s.Ctx.Reference.Current.TryGetValue(adapter, out var number)
                ? number : SampleData.For(adapter, 0, s.Ctx.Reference);
            if (value is not null)
            {
                shown = scalar && (value == "0" && Flag(s.Def, "DontDrawWhenZero")
                    || value == "-1" && Flag(s.Def, "DontDrawWhenNegOne")) ? "" : scalar ? shown + value : value;
                int max = (int)Num(Xml.Tx(s.Def, "MaxCharacters"));
                if (max > 0 && shown.Length > max) shown = shown[..max];
                fromSample = shown.Length > 0;
            }
        }
        else if (s.Opt.ShowSampleData && ClientData.LabelOf(s.Def) is { } written) shown = written;
        else if (scalar && shown.Length == 0) shown = "0";

        if (s.W > 0) shown = TextDrawer.Fit(s.Fonts, s.FontName, shown, (float)s.W);

        float px = s.Fonts.SizePx(s.FontName);

        /* Without <Height> the box is as tall as the text. The first line keeps
           the original's px + 3; every further one adds a line advance, which
           was missing until 2026-09-08 — a two-line label got a box one line
           tall, so half of it could not be clicked and the overflow
           measurement counted it short (white-space:pre, nothing is wrapped,
           so the line count is the number of breaks plus one). */
        if (s.H == 0)
        {
            int lines = shown.Length == 0 ? 1 : shown.Count(ch => ch == '\n') + 1;
            s.H = px + 3 + (lines - 1) * TextDrawer.ClientLineHeight(s.Fonts, s.FontName);
        }

        // <Height> is not even a clipping frame: a 14 px line in a 13 px label
        // shows its descenders in the game (interface_elements_window's footer).
        s.ClipContent = false;

        // An empty label has no text to draw, but it keeps the box above: the
        // element is there and can be selected.
        if (shown.Length == 0) return;

        /* Alignment: <TextCentered> sits in the Def itself,
           CenterHorizontally/Right in the <Alignment> block.

           <EndAligned> in the Def does NOT align — measured against the game on
           summary.xml (2026-08-07): both of its end-aligned labels draw their
           text starting at <Position>, where aligning inside <Width> would put
           them 4 px and 3.4 px further right. The HTML original read the tag as
           a right alignment; nothing in the format says <Width> is a box to
           align inside, and <Height> next to it is already only a clipping
           frame. The flag inside <Alignment> is a different thing
           and stays: that block is DAoCEd's own alignment editor. */
        var hAlign = HAlign.Start;
        if (Flag(s.Def, "TextCentered")) hAlign = HAlign.Center;
        else if (s.Align is not null && Flag(s.Align, "CenterHorizontally")) hAlign = HAlign.Center;
        else if (s.Align is not null && (Flag(s.Align, "Right") || Flag(s.Align, "EndAligned")))
            hAlign = HAlign.End;

        // Without <Width> the box is content-wide (CSS shrink-to-fit), and
        // then any horizontal alignment has no effect.
        if (s.W == 0) hAlign = HAlign.Start;


        string id = Xml.Tx(s.Def, "ControlId");
        if (s.Opt.ShowSampleData && ClientData.ChatColor(s.Ctx.WindowId, id) is { } picked
            && RefColor(s.Ctx.Reference.Colors, "index_color_" + s.Opt.ChatColors.GetValueOrDefault(id, picked)) is { } tint
            && TryHex(tint, out var kind)) col = kind;

        // Sample values a little paler in the editor (opacity:.92 in the original).
        if (fromSample && s.Opt.ShowEditorHints) col = col.WithAlpha((byte)(col.Alpha * 235 / 255));

        float boxW = s.W != 0 ? (float)s.W : RecordArea.Right;
        float widest = TextDrawer.Draw(c, s.Fonts, s.FontName, shown,
            new SKRect(0, 0, boxW, (float)s.H), col,
            hAlign, VAlign.Top);

        s.ContentW = widest;
        s.Drew = true;
    }

    /// <summary>Equivalent to <c>/^group_color\d+$/i</c>.</summary>
    private static bool IsGroupColor(string name)
    {
        const string prefix = "group_color";
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        string rest = name[prefix.Length..];
        return rest.Length > 0 && rest.All(char.IsAsciiDigit);
    }

    /// <summary>Six-digit hex value without <c>#</c>, as in colors.json.</summary>
    private static bool TryHex(string hex, out SKColor color)
    {
        color = default;
        if (hex.Length != 6) return false;
        if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out int v)) return false;
        color = new SKColor((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    /// <summary>
    /// List box and tree view (original 1627). Structure per the DAoCEd model:
    /// a background template, rows made of IconTemplate + TextFont, optionally
    /// a scroll bar on the right.
    /// </summary>
    private static void ListBox(SKCanvas c, ElState s)
    {
        var tpl = s.Tpl("ListBoxTemplate", "TreeControlTemplate");
        string bgN = Xml.Tx(tpl, "BackgroundTemplate");
        var bgT = bgN.Length > 0 && bgN != "none" ? s.Find(bgN) : null;

        /* A COLUMN HEADER splits the box in two, and the switch for it is
           <HeaderHorizResizeTemplate>: DAoCEd's ListboxtemplateNode reads
           HeaderHeight, HeaderBackgroundTemplate, the HeaderControls and the
           two row templates ONLY inside "if (getChild(e,
           "HeaderHorizResizeTemplate") != null)", and its hasSpecialStuff()
           asks nothing else. The body background is then not the box: its
           ControlListboxdef hands drawFullAtHeight the height
           "H - HeaderHeight" and the start "HeaderHeight", and paints the
           header band over the top with a template of its own. Drawing one
           frame across the whole height put the body's upper edge behind the
           header row instead of below it. */
        bool hasHeader = Xml.Tx(tpl, "HeaderHorizResizeTemplate").Length > 0;
        double headH = hasHeader ? Num(Xml.Tx(tpl, "HeaderHeight"), 39) : 0;
        if (headH <= 0 || headH >= s.H) headH = 0;

        bool drewBg;
        if (headH > 0)
        {
            c.Save();
            c.Translate(0, (float)headH);
            drewBg = bgT is not null && NineSlice.DrawTemplate(c, s.Tex, bgT, s.W, s.H - headH);
            c.Restore();

            // No header background of its own -> the body's, as in DAoCEd.
            string hbN = Xml.Tx(tpl, "HeaderBackgroundTemplate");
            var hbT = hbN.Length > 0 && hbN != "none"
                ? s.Find(hbN, "FullResizeImageTemplate") : null;
            hbT ??= bgT;
            drewBg |= hbT is not null && NineSlice.DrawTemplate(c, s.Tex, hbT, s.W, headH);
        }
        else
        {
            drewBg = bgT is not null && NineSlice.DrawTemplate(c, s.Tex, bgT, s.W, s.H);
        }

        if (!drewBg && s.Opt.ShowEditorHints)
        {
            Placeholders.Fill(c, s.Box, Placeholders.PanelDark);
            Placeholders.Border(c, s.Box, Placeholders.Neutral(56));
            s.ShowedSubstitute = true;
        }
        s.Drew |= drewBg;

        // The header columns are declared structure, not a run-time value —
        // they are drawn whether or not sample data is switched on.
        if (headH > 0 && s.W > 20) ListBoxHeader(c, s, tpl, headH);

        if (!s.Opt.ShowSampleData || s.W <= 20 || s.H - headH <= 12) return;

        // the def's IconTemplate, empty included, overrides the template's, as in the game
        string icoN = Xml.Sub(s.Def, "IconTemplate") is not null
            ? Xml.Tx(s.Def, "IconTemplate") : Xml.Tx(tpl, "IconTemplate");
        var icoT = s.Find(icoN, "IconTemplate", "ImageAreaTemplate");
        var isz = Pt(icoT, "Size");
        double iw = isz?.X ?? 0, ih = isz?.Y ?? 0;
        double lp = Num(Xml.Tx(tpl, "LinePadding"), 1);
        double cp = Num(Xml.Tx(tpl, "CellPadding"));
        var tf = Xml.Sub(tpl, "TextFont");
        // An empty name is a list of icons without text, as for the pulsing spells.
        bool named = s.FontName.Length > 0 || Xml.Sub(tf, "Name") is null || Xml.NameOf(tf).Length > 0;
        bool tree = s.Tag == "TreeControlDef";
        string fn = s.FontName.Length > 0 ? s.FontName
            : tree ? First(tpl, "FontName") : Xml.NameOf(tf, "TokaFontRegular10");
        if (fn.Length == 0) fn = "TokaFontRegular10";
        var col = tree ? ColorOf(tpl, "FontColor", TextDefault) : ColorOf(tf, "ColorNormal", TextDefault);
        // The packages keep the offsets inside <TextFont>.
        double tlo = Num(First(tf, "TextLeftOffset")) + Num(Xml.Tx(tpl, "TextLeftOffset"));
        double tto = Num(First(tf, "TextTopOffset")) + Num(Xml.Tx(tpl, "TextTopOffset"));

        /* Measured in game on merchant, key_config and title: the pitch is one
           text line plus <LinePadding>, whatever the icon's height (16 px icons
           in 18 px rows), and the first row starts one <LinePadding> down. */
        // A tree goes by its icon instead (stats_spells: 16 px icons in 17 px rows).
        // Without a font a line is 12 px high. With <LinePadding>-12 all rows then share
        // one place, and the newest entry covers the others (custom18, the pulsing spells).
        double rowH = (tree && ih > 0 ? ih : named ? TextDrawer.ClientLineHeight(s.Fonts, fn) : 12) + lp;
        if (rowH < 0) return;
        // Those icons stand above the box, and the client does not cut them off.
        if (rowH == 0) s.ClipContent = false;

        // keep the scroll bar space on the right free
        double sb = Flag(tpl, "DrawScroll") ? 8 : 0;
        double top = tree ? Num(Xml.Tx(tpl, "OffsetY")) : headH + lp + tto;
        // The last row needs no padding below it.
        int rows = rowH == 0 ? int.MaxValue : (int)Math.Max(0, Math.Floor((s.H - top + lp) / rowH));

        /* <AlternateRowName>/<SelectedRowName> are HorizontalResizeImage
           templates laid under every other row and under the selected one.
           DAoCEd puts them at "HeaderHeight + LinePadding + AlternateRowOffset"
           and spaces them by the TEMPLATE's own height while its text rows
           advance by the font height — the two therefore drift apart in its
           preview. Here one row pitch serves both. */
        var altT = RowStripe(s, Xml.Tx(tpl, "AlternateRowName"));
        var selT = RowStripe(s, Xml.Tx(tpl, "SelectedRowName")) ?? altT;
        double altOff = Num(Xml.Tx(tpl, "AlternateRowOffset"), -2);
        double selOff = Num(Xml.Tx(tpl, "SelectedRowOffset"), -2);
        bool showAlt = altT is not null && Flag(tpl, "DisplayAlternateRow");

        /* Columns (TreeControlDef only): <Column1Offset>/<Column1Width> and
           <Column2Offset>/<Column2Width> say where the two text columns start
           and how wide they are. Without those values a single column is
           drawn that fills the rest of the row. */
        double c1o = Num(Xml.Tx(s.Def, "Column1Offset"), double.NaN);
        double c1w = Num(Xml.Tx(s.Def, "Column1Width"), double.NaN);
        double c2o = Num(Xml.Tx(s.Def, "Column2Offset"), double.NaN);
        double c2w = Num(Xml.Tx(s.Def, "Column2Width"), double.NaN);
        bool hasCols = tree && !double.IsNaN(c1o) && !double.IsNaN(c1w);

        string list = SampleData.AdapterOf(s.Def);
        string[]? lines = s.Ctx.Reference.Texts.ContainsKey(list)
            ? SampleData.For(list, 0, s.Ctx.Reference)!.Split('\n') : null;
        if (lines is [""]) lines = Array.Empty<string>();
        int[] starts = s.Ctx.Reference.Columns.GetValueOrDefault(list) ?? new[] { 0 };

        var shown = (lines ?? Enumerable.Range(1, 6).Select(i => $"Entry {i}\tValue {i}")).Select(ListRow.Parse).ToList();
        if (tree && lines is not null)
        {
            int group = -1;
            shown = shown.Where(row =>
            {
                if (row.Icon is not null) return IsOpen(s, group);
                row.Group = ++group;
                return true;
            }).ToList();
        }
        s.HiddenRows = lines is null ? 0 : Math.Max(0, shown.Count - rows);
        int first = Math.Min(s.HiddenRows, s.Opt.Scrolled.GetValueOrDefault(s.Def));

        for (int r = 0; r < Math.Min(rows, shown.Count - first); r++)
        {
            var row = shown[first + r];
            double y = top + r * rowH;

            // Row 0 stands for the selected one, every other row after it for
            // the alternating background.
            var stripe = r == 0 ? selT : (showAlt && r % 2 == 1 ? altT : null);
            if (stripe is not null)
            {
                double sh = Num(Xml.Tx(stripe, "Height"), rowH - lp);
                double sw = Math.Max(0, s.W - 2 * cp);
                if (sh > 0 && sw > 0)
                {
                    c.Save();
                    c.Translate((float)cp, (float)(y + (r == 0 ? selOff : altOff)));
                    NineSlice.DrawHResize(c, s.Tex, stripe, sw, sh);
                    c.Restore();
                }
            }

            if (row.Group is { } index)
            {
                s.Groups.Add((index, SKRect.Create(0, (float)y, (float)(s.W - sb), (float)rowH)));
                TreeGroup(c, s, s.Find(Xml.Tx(tpl, "CheckBoxTemplate"), "CheckBoxTemplate"), row.Cells[0], y, IsOpen(s, index));
                continue;
            }

            // A list that names no icon template goes by its own <IconSize>, else 16 px.
            var own = row.Icon is not null && iw == 0 ? Pt(tpl, "IconSize") ?? new(16, 16) : new((float)iw, (float)ih);
            double iconW = own.X;
            if (row.Icon is not null)
            {
                var cell = SKRect.Create((float)(tree && hasCols ? c1o : cp), (float)y, (float)iconW, (float)own.Y);
                if (row.Icon.Length > 0 && !GameIcon.Draw(c, s.Ctx, row.Icon, cell) && s.Opt.ShowEditorHints)
                    Placeholders.ContentAtRuntimeCell(c, cell, 71);
            }
            else if (iw > 0 && ih > 0 && lines is null)
            {
                var cell = new SKRect((float)cp, (float)y, (float)(cp + iw), (float)(y + ih));
                c.Save();
                c.ClipRect(cell);
                c.Translate(cell.Left, cell.Top);
                bool drewIcon = NineSlice.DrawArea(c, s.Tex, icoT, iw, ih);
                c.Restore();
                if (!drewIcon && s.Opt.ShowEditorHints) Placeholders.ContentAtRuntimeCell(c, cell, 71);
            }

            void Cell(double left, double width, string text)
            {
                if (width <= 0 || !named) return;
                var box = new SKRect((float)left, (float)y,
                    (float)(left + width), (float)(y + rowH - lp));
                c.Save();
                c.ClipRect(box);
                TextDrawer.Draw(c, s.Fonts, fn, text, box, row.Lit ? ColorOf(tf, "ColorHighlit", col) : col, HAlign.Start, VAlign.Top);
                c.Restore();
            }

            string[] cells = row.Cells;

            if (hasCols)
            {
                // column 2 ends at the list edge at the latest (minus the scroll bar)
                // and both stand behind the icon
                double at1 = c1o + iconW + Num(Xml.Tx(tpl, "TextOffset")), at2 = c2o + iconW;
                string name = cells[0];
                // The client leaves out the letters that do not fit, rather than cutting one in half.
                while (name.Length > 0 && TextDrawer.ClientWidth(s.Fonts, fn, name) > c1w) name = name[..^1];
                Cell(at1, Math.Max(0, s.W - at1 - sb), name);
                if (cells.Length > 1 && !double.IsNaN(c2o) && !double.IsNaN(c2w) && at2 < s.W - sb)
                    Cell(at2, Math.Min(c2w, Math.Max(0, s.W - at2 - sb)), cells[1]);
            }
            else
            {
                double indent = cp + (iconW > 0 ? iconW + 2 : 0) + tlo;
                for (int i = 0; i < Math.Min(cells.Length, starts.Length); i++)
                    Cell(indent + starts[i], Math.Max(0, s.W - indent - starts[i] - sb), cells[i]);
            }
        }

        // The bar only appears when there is something to scroll to.
        if (lines is not null && s.HiddenRows == 0) return;
        if ((sb > 0 || tree) && DrawScrollbar(c, s, tpl, headH,
                lines is null ? 0.6 : rows / (double)shown.Count, first / (double)Math.Max(1, s.HiddenRows))) return;

        if (sb > 0 && s.Opt.ShowEditorHints)
        {
            var bar = new SKRect((float)(s.W - sb), 0, (float)s.W, (float)s.H);
            Placeholders.Fill(c, bar, Placeholders.Neutral(26));
            using var p = new SKPaint
            {
                Color = Placeholders.Neutral(56), IsStroke = true, StrokeWidth = 1,
            };
            c.DrawLine(bar.Left + 0.5f, 0, bar.Left + 0.5f, (float)s.H, p);
        }
    }

    /// <summary>One line of a list, see the notes on demo.json in <see cref="ReferenceData"/>.</summary>
    private sealed record ListRow(string? Icon, bool Lit, string[] Cells)
    {
        /// <summary>Set for the heading of a tree group.</summary>
        public int? Group { get; set; }

        public static ListRow Parse(string line)
        {
            int bar = line.StartsWith('#') ? line.IndexOf('|') : -1;
            string? icon = bar > 0 ? line[1..bar] : null;
            bool lit = icon?.StartsWith('!') == true;
            return new ListRow(lit ? icon![1..] : icon, lit, line[(bar + 1)..].Split('\t'));
        }
    }

    private static bool IsOpen(ElState s, int group) => group == 0 != s.Opt.Toggled.Contains((s.Def, group));

    /// <summary>
    /// The heading of a tree group: a check box to the client, ticked while the
    /// group is closed. That gives an open one its bright icon and the normal colour.
    /// </summary>
    private static void TreeGroup(SKCanvas c, ElState s, XElement? box, string name, double y, bool open)
    {
        var size = Pt(box, "Size") ?? new SKPoint(16, 16);
        var font = Xml.Sub(box, "Font");
        var offset = Pt(font, "TextOffset") ?? new SKPoint(size.X + 3, 0);
        string state = open ? "Normal" : "Pressed";

        c.Save();
        c.Translate(0, (float)y);
        NineSlice.DrawArea(c, s.Tex, box, size.X, size.Y, state);
        TextDrawer.Draw(c, s.Fonts, Xml.NameOf(font, "TokaFontRegular10"), name,
            SKRect.Create(offset.X, offset.Y, (float)s.W - offset.X, size.Y),
            ColorOf(font, "Color" + state, TextDefault), HAlign.Start, VAlign.Top);
        c.Restore();
    }

    /// <summary>
    /// The scroll bar of a list, from &lt;ScrollbarTemplate&gt;: gutter and thumb,
    /// right-aligned, between the two buttons. Placement measured in game on the
    /// merchant list. The thumb is as long as the part of the rows that is visible.
    /// False when the package has no thumb template.
    /// </summary>
    private static bool DrawScrollbar(SKCanvas c, ElState s, XElement? tpl, double headH,
        double part, double at)
    {
        var bar = s.Find(Xml.Tx(tpl, "ScrollbarTemplate"), "VerticalScrollbarTemplate");
        var thumb = s.Find(Xml.Tx(bar, "ThumbVResizeTemplate"), "VerticalResizeImageTemplate");
        if (thumb is null) return false;

        double width = NumNz(Xml.Tx(bar, "Width"), 16);
        double Button(string tag) => Pt(s.Find(Xml.Tx(bar, tag), "ButtonTemplate"), "Size")?.Y ?? 0;

        double x = s.W - width - Num(Xml.Tx(tpl, "ScrollbarRightOffset"));
        double top = headH + Num(Xml.Tx(tpl, "ScrollbarTopOffset")) + Button("UpButtonTemplate");
        double length = s.H - top - Num(Xml.Tx(tpl, "ScrollbarBottomOffset")) - Button("DownButtonTemplate");
        if (length <= 0) return true;

        c.Save();
        c.Translate((float)x, (float)top);
        var gutter = s.Find(Xml.Tx(bar, "GutterVResizeTemplate"), "VerticalResizeImageTemplate");
        if (gutter is not null) NineSlice.DrawVResize(c, s.Tex, gutter, width, length);
        double size = Math.Max(8, Math.Floor(length * part));
        c.Translate(0, (float)Math.Floor((length - size) * at));
        NineSlice.DrawVResize(c, s.Tex, thumb, width, size);
        c.Restore();
        return true;
    }

    /// <summary>
    /// The row background named by <c>AlternateRowName</c>/
    /// <c>SelectedRowName</c> — a HorizontalResizeImage template, or nothing
    /// when the name is empty or "none".
    /// </summary>
    private static XElement? RowStripe(ElState s, string name) =>
        name.Length > 0 && name != "none"
            ? s.Find(name, "HorizontalResizeImageTemplate")
            : null;

    /// <summary>
    /// The column header of a list box (DAoCEd's <c>Listboxheader</c>). Every
    /// &lt;HeaderControl&gt; names a &lt;ListBoxHeaderTemplate&gt;, whose
    /// &lt;Texture&gt; holds the column icon at &lt;Size&gt; and whose
    /// &lt;TextFont&gt; carries the caption colour; the caption sits directly
    /// BELOW the icon (<c>labelPosY = current.getHeight()</c>).
    ///
    /// <para>Where the columns sit horizontally is the one thing the format
    /// does not say. It declares &lt;HeaderLeftOffset&gt; and
    /// &lt;HeaderRightOffset&gt; — and DAoCEd reads neither: its
    /// ControlListboxdef puts header <c>i</c> at the hard-coded
    /// <c>10 + 50 * i</c>, which is why seven columns end halfway across the
    /// list in its preview. The client sizes them from the run-time table (the
    /// HeaderHorizResizeTemplate is the handle to drag them by), so any
    /// preview has to choose. Here they are spread evenly between the two
    /// offsets the format does declare, which at least fills the box the way
    /// the game does.</para>
    /// </summary>
    private static void ListBoxHeader(SKCanvas c, ElState s, XElement? tpl, double headH)
    {
        var heads = tpl?.Elements()
            .Where(e => e.Name.LocalName.Equals("HeaderControl", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => Num(Xml.Tx(e, "Column")))
            .ToList();
        if (heads is null || heads.Count == 0) return;

        double lo = Num(Xml.Tx(tpl, "HeaderLeftOffset"), 3);
        double ro = Num(Xml.Tx(tpl, "HeaderRightOffset"), 3);
        double to = Num(Xml.Tx(tpl, "HeaderTopOffset"), 2);
        double avail = s.W - lo - ro;
        if (avail <= 0 || headH - to <= 0) return;
        var captions = s.Opt.ShowSampleData && s.Ctx.Reference.Headers.TryGetValue(SampleData.AdapterOf(s.Def), out var known)
            && known.Length == heads.Count ? known : null;
        double colW = avail / heads.Count;

        for (int i = 0; i < heads.Count; i++)
        {
            string name = Xml.Tx(heads[i], "TemplateName");
            var ht = s.Find(name, "ListBoxHeaderTemplate");
            if (ht is null)
            {
                // Into the inspection report with it, as for any other
                // template a package names and does not have.
                if (name.Length > 0 && name != "none")
                    s.Ctx.Package.MissingTemplates.Add(name);
                continue;
            }

            var isz = Pt(Xml.Sub(ht, "Texture"), "Size");
            double iw = isz?.X ?? 0, ih = isz?.Y ?? 0;

            var cell = captions is null
                ? new SKRect((float)(lo + i * colW), (float)to, (float)(lo + (i + 1) * colW), (float)headH)
                : new SKRect(captions[i].X, (float)to,
                    i + 1 < captions.Length ? captions[i + 1].X : (float)(s.W - ro), (float)headH);
            c.Save();
            c.ClipRect(cell);
            c.Translate(cell.Left, cell.Top);

            if (iw > 0 && ih > 0 && !NineSlice.DrawArea(c, s.Tex, ht, iw, ih, "Normal"))
                Placeholders.ContentAtRuntimeCell(c,
                    new SKRect(0, 0, (float)iw, (float)ih), 71);

            /* The caption comes from the run-time table, so it is a sample
               like any other; DAoCEd's own answer is the literal word "Test"
               for every column. The template name says more than that and
               costs nothing — "listboxheader_level" reads as "Level". */
            if (s.Opt.ShowSampleData)
            {
                var tf = Xml.Sub(ht, "TextFont");
                var box = new SKRect(0, (float)ih, cell.Width, (float)(headH - to));
                if (box.Height > 0)
                    TextDrawer.Draw(c, s.Fonts, Xml.NameOf(tf, "TokaFontBold10"),
                        captions?[i].Caption ?? HeaderCaption(name), box,
                        ColorOf(tf, "ColorNormal", TextDefault),
                        HAlign.Start, VAlign.Top);
            }

            c.Restore();
            s.Drew = true;
        }
    }

    /// <summary>
    /// Readable caption for a header template name: the tail after the last
    /// underscore, capitalised. A naming convention, not the format — see
    /// <see cref="ListBoxHeader"/> for why a preview has to invent one at all.
    /// </summary>
    private static string HeaderCaption(string templateName)
    {
        int cut = templateName.LastIndexOf('_');
        string tail = cut >= 0 && cut < templateName.Length - 1
            ? templateName[(cut + 1)..] : templateName;
        return tail.Length == 0 ? "—" : char.ToUpperInvariant(tail[0]) + tail[1..];
    }

    /// <summary>
    /// Text area and chat window (original 1706).
    ///
    /// TextArea has a template of its own (<c>TextAreaTemplate</c>) with
    /// BackgroundTemplate, TextOffset and Font — it is NOT a list box with
    /// rows and icons.
    /// </summary>
    private static void TextArea(SKCanvas c, ElState s)
    {
        var taT = s.Tpl("TextAreaTemplate", "ChatControlTemplate");
        string bgN = Xml.Tx(taT, "BackgroundTemplate");
        var taBg = bgN.Length > 0 && bgN != "none" ? s.Find(bgN) : null;

        bool drewBg = taBg is not null && s.W != 0 && s.H != 0
            && NineSlice.DrawTemplate(c, s.Tex, taBg, s.W, s.H);
        if (!drewBg)
        {
            if (s.Opt.ShowEditorHints)
            {
                Placeholders.Fill(c, s.Box, new SKColor(8, 10, 14, 128));
                Placeholders.Border(c, s.Box, Placeholders.Neutral(56));
            }
            s.ShowedSubstitute = true;
        }
        s.Drew |= drewBg;

        if (s.Tag == "ChatControlDef" && s.Opt.ShowSampleData)
        {
            DrawChat(c, s, taT);
            return;
        }

        var off = Pt(taT, "TextOffset") ?? new SKPoint(3, 3);
        var taF = Xml.Sub(taT, "Font");
        string fn = s.FontName.Length > 0 ? s.FontName : Xml.NameOf(taF, "TokaFontRegular10");
        var col = ColorOf(taF, "ColorNormal", TextDefault);

        var box = new SKRect(off.X, off.Y, (float)s.W - 2, (float)s.H - 2);
        if (box.Width <= 0 || box.Height <= 0) return;

        if (s.Opt.ShowSampleData)
        {
            string raw = s.Text.Length > 0
                ? s.Text
                : SampleData.For(SampleData.AdapterOf(s.Def), 0, s.Ctx.Reference) ?? "";
            if (raw.Length == 0) return;

            /* <HasHotspots>/<HotspotDelineator>: inside the text a delimiter
               (usually "{") marks clickable spots — quest goals in the game,
               say. They are highlighted in colour so it is visible that the
               area is interactive. */
            string del = Xml.Tx(s.Def, "HotspotDelineator");
            if (Flag(s.Def, "HasHotspots") && del.Length > 0 && raw.Contains(del))
            {
                var parts = raw.Split(del);
                var runs = new List<TextDrawer.Run> { new(parts[0], col) };
                for (int i = 1; i < parts.Length; i++)
                    runs.Add(new TextDrawer.Run(parts[i], new SKColor(0x7F, 0xC4, 0xE8), true));
                c.Save();
                c.ClipRect(box);
                TextDrawer.DrawRuns(c, s.Fonts, fn, runs, box);
                c.Restore();
            }
            else
            {
                c.Save();
                c.ClipRect(box);
                string wrapped = TextDrawer.Wrap(s.Fonts, fn, raw, box.Width);
                if (Flag(s.Def, "HasHotspots")) Hotspots(c, s, fn, wrapped, box, col, ColorOf(taF, "ColorActive", col));
                else TextDrawer.Draw(c, s.Fonts, fn, wrapped, box, col, HAlign.Start, VAlign.Top);
                c.Restore();
            }
        }
        else if (s.Text.Length > 0)
        {
            c.Save();
            c.ClipRect(box);
            TextDrawer.Draw(c, s.Fonts, fn, TextDrawer.Wrap(s.Fonts, fn, s.Text, box.Width),
                box, col, HAlign.Start, VAlign.Top);
            c.Restore();
        }
    }

    /// <summary>
    /// Without a delineator the client makes every [word] clickable and draws it in
    /// &lt;ColorActive&gt;, brackets included, also across a line break.
    /// </summary>
    private static void Hotspots(SKCanvas c, ElState s, string font, string text, SKRect box,
        SKColor normal, SKColor active)
    {
        float advance = TextDrawer.ClientLineHeight(s.Fonts, font);
        bool open = false;
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            int from = 0;
            while (from < lines[i].Length)
            {
                int cut = lines[i].IndexOf(open ? ']' : '[', from);
                int to = cut < 0 ? lines[i].Length : open ? cut + 1 : cut;
                if (to > from)
                {
                    float x = box.Left + TextDrawer.ClientWidth(s.Fonts, font, lines[i][..from]);
                    float y = box.Top + i * advance, width = TextDrawer.ClientWidth(s.Fonts, font, lines[i][from..to]);
                    TextDrawer.Draw(c, s.Fonts, font, lines[i][from..to],
                        new SKRect(x, y, x + width, y + advance), open ? active : normal, HAlign.Start, VAlign.Top);
                }
                if (cut < 0) break;
                open = !open;
                from = to;
            }
        }
    }

    /// <summary>
    /// Sample lines of the chat window. Lines in the reference data start with
    /// <c>~RRGGBB</c> — that is the colour of the line, not text.
    /// The newest line sits at the bottom, as in the game.
    /// </summary>
    private static void DrawChat(SKCanvas c, ElState s, XElement? tpl)
    {
        // In game the settings of a tab decide what it shows; here a tab with a known
        // name has lines of its own. Otherwise <BufferName> picks them (chat, system, …)
        string bufN = Xml.Tx(s.Def, "BufferName");
        if (bufN.Length == 0) bufN = "chat";
        if (!s.Ctx.Reference.Buffers.TryGetValue(s.Ctx.ChatTab, out var lines)
            && !s.Ctx.Reference.Buffers.TryGetValue(bufN, out lines))
            s.Ctx.Reference.Buffers.TryGetValue("chat", out lines);
        if (lines is null || lines.Count == 0) return;

        string fn = s.FontName.Length > 0 ? s.FontName : First(tpl, "FontName", "Font");
        if (fn.Length == 0) fn = "TokaFontRegular11";
        if (s.Opt.Look is { } look) fn += "@" + look.FontSize;

        float rowH = TextDrawer.ClientLineHeight(s.Fonts, fn) + (float)Num(Xml.Tx(s.Def, "LinePadding"));
        var off = Pt(s.Def, "TextOffset") ?? new SKPoint(4, 2);
        var box = new SKRect(off.X, 0, (float)s.W - off.X, (float)s.H - off.Y);
        if (box.Width <= 0 || box.Height <= 0) return;

        // The client indents what it breaks onto the next line by one space.
        var rows = lines.Concat(s.Opt.ChatLines).Select(SplitChatColor)
            .SelectMany(l => TextDrawer.Wrap(s.Fonts, fn, l.Text, box.Width).Split('\n')
                .Select((t, i) => (Text: i == 0 ? t : " " + t, l.Color)))
            .ToList();
        int visible = (int)(box.Bottom / rowH);
        s.HiddenRows = Math.Max(0, rows.Count - visible);
        int back = Math.Clamp(s.Opt.Scrolled.GetValueOrDefault(s.Def), 0, s.HiddenRows);

        c.Save();
        c.ClipRect(box);
        float y = box.Bottom - rowH;
        for (int i = rows.Count - 1 - back; i >= 0 && y >= 0; i--, y -= rowH)
            TextDrawer.DrawClientLine(c, s.Fonts, fn, rows[i].Text, box.Left, y, rows[i].Color);
        c.Restore();

        if (s.HiddenRows > 0)
            DrawScrollbar(c, s, tpl, 0, visible / (double)rows.Count, 1 - back / (double)s.HiddenRows);
    }

    /// <summary>Split off a leading <c>~RRGGBB</c> (original line 1731).</summary>
    private static (string Text, SKColor Color) SplitChatColor(string line)
    {
        if (line.Length >= 7 && line[0] == '~'
            && TryHex(line[1..7], out var col))
            return (line[7..], col);
        return (line, TextDefault);
    }
}
