using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;
using Xunit;

namespace DaocUiForge.Tests;

/// <summary>What the client adds to a window while it runs.</summary>
public class ClientDataTests
{
    private static Package Pkg(string body) => PackageLoader.Load(new Dictionary<string, byte[]>(StringComparer.Ordinal)
    {
        ["windows.xml"] = Encoding.UTF8.GetBytes($"<Interface>{body}</Interface>"),
    });

    private static RenderedWindow Render(Package pkg, RenderOptions? opt = null)
    {
        using var ctx = new RenderContext(pkg, opt ?? new RenderOptions());
        return WindowRenderer.Render(ctx, pkg.Windows[0]);
    }

    private static RenderedElement? ById(RenderedWindow r, string id) =>
        r.Elements.FirstOrDefault(e => Xml.Tx(e.Def, "ControlId") == id);

    private static string Label(string id, string text = "x") =>
        $"<LabelDef><ControlId>{id}</ControlId><Position><X>0</X><Y>0</Y></Position><Width>10</Width><Height>10</Height><Label>{text}</Label></LabelDef>";

    // --- war map ---------------------------------------------------------

    [Fact]
    public void AWarMapSymbol_StandsOnItsTile_AndItsClickAreaWithIt()
    {
        var spot = ClientData.WarMapSpot("realmwar_alb", "1400")!;
        var pkg = Pkg($"""
            <WindowTemplate><Name>realmwar_alb</Name><Width>400</Width><Height>400</Height>
              <ImageAreaDef><ControlId>{spot.Tile}</ControlId><Position><X>100</X><Y>50</Y></Position><Width>128</Width><Height>128</Height></ImageAreaDef>
              {Label("1400")}{Label("3400")}
            </WindowTemplate>
            """);
        using var r = Render(pkg);

        var box = ById(r, "1400")!.Bounds;
        Assert.InRange(box.MidX, 100 + spot.X - 1, 100 + spot.X + 1);
        Assert.InRange(box.MidY, 50 + spot.Y - 1, 50 + spot.Y + 1);
        Assert.Equal(box, ById(r, "3400")!.Bounds);
    }

    [Fact]
    public void AWarMapSymbolWithoutAFixedPlace_IsHidden()
    {
        // 1100 is a destination marker: it needs a destination.
        var pkg = Pkg($"<WindowTemplate><Name>realmwar_alb</Name><Width>400</Width><Height>400</Height>{Label("1100")}{Label("50")}</WindowTemplate>");
        using var r = Render(pkg);

        Assert.False(ById(r, "1100") is { Visible: true });
        Assert.True(ById(r, "50") is { Visible: true });
    }

    [Theory]
    [InlineData("realmwar_alb"), InlineData("realmwar_mid"), InlineData("realmwar_hib"), InlineData("realmwar_agramon")]
    public void EveryWarMapPage_HasItsSymbols(string page) => Assert.True(ClientData.IsWarMap(page));

    [Fact]
    public void ARealmButtonOfTheWarMap_LeadsToThatPage()
    {
        var pkg = Pkg("""
            <WindowTemplate><Name>realmwar_alb</Name><CheckBoxDef><ControlId>2000</ControlId></CheckBoxDef></WindowTemplate>
            <WindowTemplate><Name>realmwar_hib</Name></WindowTemplate>
            """);
        var button = pkg.Windows[0].Node.Element("CheckBoxDef")!;

        Assert.Equal("realmwar_hib", WindowEvents.WarMapPage(pkg, button)?.Id);
        Assert.Null(WindowEvents.WarMapPage(pkg, XElement.Parse("<CheckBoxDef><ControlId>2000</ControlId></CheckBoxDef>")));
    }

    // --- drop-down lists and check boxes ---------------------------------

    [Fact]
    public void TheZoneList_FollowsTheRegion()
    {
        var combo = Pkg("<WindowTemplate><Name>map_window</Name><ComboBoxDef><ControlId>1001</ControlId></ComboBoxDef></WindowTemplate>")
            .Windows[0].Node.Element("ComboBoxDef")!;

        Assert.Equal("Albion", ClientData.ChoicesOf(combo, 1)!.Items[0]);
        Assert.Equal("Midgard", ClientData.ChoicesOf(combo, 100)!.Items[0]);
        Assert.Equal("Hibernia", ClientData.ChoicesOf(combo, 200)!.Items[0]);
    }

    [Fact]
    public void TheOptions_HaveChoicesAndTicks()
    {
        var win = Pkg("""
            <WindowTemplate><Name>options_window</Name>
              <ComboBoxDef><ControlId>1001</ControlId></ComboBoxDef>
              <CheckBoxDef><ControlId>1017</ControlId></CheckBoxDef>
              <CheckBoxDef><ControlId>1012</ControlId></CheckBoxDef>
            </WindowTemplate>
            """).Windows[0].Node;
        var volume = ClientData.ChoicesOf(win.Element("ComboBoxDef")!, 1)!;
        var boxes = win.Elements("CheckBoxDef").ToArray();

        Assert.Equal("Full", volume.Items[volume.Default]);
        Assert.True(ClientData.IsTicked(boxes[0]));
        Assert.False(ClientData.IsTicked(boxes[1]));
    }

    // --- tooltips --------------------------------------------------------

    [Fact]
    public void AnAttributeTooltip_ShowsTotalAndBase()
    {
        var lines = ClientData.TooltipLines("3", adapter => adapter == "stats_constitution" ? "75" : "?");

        Assert.Equal(new[] { ("75", " Constitution Total"), ("75", " Base") }, lines);
    }

    [Fact]
    public void AnAttributeTooltip_NamesWhatSpellsAddOrTake()
    {
        Assert.Equal(new[] { ("179", " Constitution Total"), ("129", " Base"), ("+50", " Buffs/Debuffs") },
            ClientData.TooltipLines("3", _ => "179", _ => 50));
        Assert.Equal(new[] { ("100", " Strength Total"), ("120", " Base"), ("--20", " Buffs/Debuffs") },
            ClientData.TooltipLines("1", _ => "100", _ => -20));
    }

    [Fact]
    public void AnAttributeTooltip_NamesItemsAndRealmAbilities()
    {
        var data = ReferenceData.Default;
        Assert.Equal(new[]
            {
                ("217", " Dexterity Total"), ("70", " Base"), ("+68/94", " Item Bonus"),
                ("+22", " Realm Ability Bonus"), ("+57", " Buffs/Debuffs"),
            },
            ClientData.TooltipLines("2", a => data.Current[a], data.BuffOf, a => data.Bonuses.GetValueOrDefault(a)));
    }

    [Fact]
    public void AnUnknownTooltip_IsEmpty()
    {
        Assert.Empty(ClientData.TooltipLines("99999", _ => ""));
        Assert.Empty(ClientData.TooltipLines("", _ => ""));
    }

    // --- sample data -----------------------------------------------------

    [Fact]
    public void ATextMadeOfOtherAdapters_FollowsThem()
    {
        var values = new TestValues();
        values.Set(ReferenceData.Default, "stats_name", "Somebody", "");
        var data = values.Apply(ReferenceData.Default);

        Assert.Equal("Somebody", SampleData.For("summary_title", 0, data));
    }

    [Fact]
    public void ATextThatNamesItself_Ends()
    {
        var values = new TestValues();
        values.Set(ReferenceData.Default, "stats_name", "{stats_name}", "");

        Assert.Equal("{stats_name}", SampleData.For("stats_name", 0, values.Apply(ReferenceData.Default)));
    }

    /// <summary>A misspelt placeholder would show up in the preview with its braces.</summary>
    [Fact]
    public void EveryPlaceholderOfTheSampleData_IsFilled()
    {
        var data = ReferenceData.Default;
        var left = data.Texts.Keys.Where(k => Regex.IsMatch(SampleData.Expand(data.Texts[k], data), @"\{\w+\}"));

        Assert.Empty(left);
    }

    // --- fourth quickbar -------------------------------------------------

    private static string Options(int height = 600)
    {
        string Box(string id, int x, string label, int width) =>
            $"<CheckBoxDef><ControlId>{id}</ControlId><TemplateName>generic_check</TemplateName><Position><X>{x}</X><Y>485</Y></Position><Data>{label}</Data><LabelWidth>{width}</LabelWidth></CheckBoxDef>";
        return $"""
            <WindowTemplate><Name>options_window</Name><Width>390</Width><Height>{height}</Height>
              {Box("1017", 170, "One", 35)}{Box("1018", 215, "Two (Alt)", 70)}{Box("1019", 290, "Three (Ctrl)", 70)}
              <LabelDef><ControlId>7</ControlId><Position><X>10</X><Y>550</Y></Position><Width>50</Width><Height>12</Height><Label>below</Label></LabelDef>
              <LabelDef><ControlId>8</ControlId><Position><X>10</X><Y>100</Y></Position><Width>50</Width><Height>12</Height><Label>above</Label></LabelDef>
            </WindowTemplate>
            """;
    }

    [Fact]
    public void TheFourthQuickbar_MovesWhatIsBelowItAndGrowsTheWindow()
    {
        var pkg = Pkg(Options());
        using var plain = Render(pkg);
        using var four = Render(pkg, new RenderOptions { FourthQuickbar = true });

        Assert.Equal(plain.Bitmap.Height + 52, four.Bitmap.Height);
        Assert.Equal(ById(plain, "7")!.Bounds.Top + 52, ById(four, "7")!.Bounds.Top);
        Assert.Equal(ById(plain, "8")!.Bounds.Top, ById(four, "8")!.Bounds.Top);
        Assert.Equal(new[] { "Shift paging", "1", "2", "3", "4" },
            four.Elements.Where(e => e.Def.Name == "CheckBoxDef").Select(e => Xml.Tx(e.Def, "Data")));
        Assert.Equal(new[] { "Plain", "Alt", "Ctrl", "Win" }, four.Elements.Where(e => e.Def.Name == "ComboBoxDef")
            .Select(e => ClientData.ChoicesOf(e.Def, 1)!).Select(c => c.Items[c.Default]));
        // The window of the package itself stays as it is.
        Assert.Equal(3, pkg.Windows[0].Node.Elements("CheckBoxDef").Count());
    }

    [Fact]
    public void TheSwitchesOfTheOptions_BelongToTheirBars()
    {
        var four = FourthQuickbar.BarSwitches(Pkg(Options()).Windows[0].Node).ToArray();
        Assert.Equal(new[] { ("1", "quickbar"), ("2", "quickbar2"), ("3", "quickbar3"), ("4", "quickbar4") },
            four.Select(s => (Xml.Tx(s.Box, "Data"), s.Bar)));

        // A layout Eden does not extend keeps its own three.
        var three = FourthQuickbar.BarSwitches(Pkg(Options(height: 620)).Windows[0].Node);
        Assert.Equal(new[] { ("1017", "quickbar"), ("1018", "quickbar2"), ("1019", "quickbar3") },
            three.Select(s => (Xml.Tx(s.Box, "ControlId"), s.Bar)));
    }

    [Fact]
    public void AKeyOfAnotherQuickbar_IsSwapped()
    {
        var options = new RenderOptions { FourthQuickbar = true };
        using var r = Render(Pkg(Options()), options);
        var keys = r.Elements.Where(e => e.Def.Name == "ComboBoxDef").Select(e => e.Def).ToArray();
        string[] Rows(int bar) => FourthQuickbar.Rows(keys[bar], ClientData.ChoicesOf(keys[bar], 1)!.Items, options).ToArray();

        Assert.Equal(new[] { "Plain (swap 1)", "Alt (swap 2)", "Ctrl", "Win (swap 4)", "Shift", "None" }, Rows(2));

        FourthQuickbar.Pick(keys[2], 0, options);
        Assert.Equal(new[] { "Plain", "Alt (swap 2)", "Ctrl (swap 1)", "Win (swap 4)", "Shift", "None" }, Rows(2));

        FourthQuickbar.Pick(keys[2], 5, options);
        FourthQuickbar.Pick(keys[1], 5, options);
        Assert.Equal("Plain", Rows(2)[0]);
        Assert.Equal(5, options.Picked[keys[2]]);
    }

    [Fact]
    public void AnotherLayoutOfTheOptions_GetsNoFourthQuickbar()
    {
        var pkg = Pkg(Options(height: 620));
        Assert.False(FourthQuickbar.Fits(pkg.Windows[0].Node));
        using var r = Render(pkg, new RenderOptions { FourthQuickbar = true });
        Assert.DoesNotContain(r.Elements, e => FourthQuickbar.IsAdded(e.Def));
    }

    // --- inventory -------------------------------------------------------

    [Fact]
    public void TheInventoryTab_NeedsTheClientsPicture()
    {
        const string index = "<WindowTemplate><Name>stats_index_window</Name><CheckBoxDef><ControlId>1001</ControlId></CheckBoxDef></WindowTemplate>";
        var without = Pkg(index);
        Assert.Null(WindowEvents.Target(without, without.Windows[0].Node.Element("CheckBoxDef")!));

        var with = PackageLoader.Load(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["windows.xml"] = Encoding.UTF8.GetBytes($"<Interface>{index}</Interface>"),
            ["oldstyle/pperdoll.bmp"] = new byte[] { 1 },
        });
        Assert.Same(Inventory.Window, WindowEvents.Target(with, with.Windows[0].Node.Element("CheckBoxDef")!));
    }
}
