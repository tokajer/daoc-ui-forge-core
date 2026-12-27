using System.Text;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;
using Xunit;

namespace DaocUiForge.Tests;

public class SimulationTests
{
    private static readonly ReferenceData Data = ReferenceData.Default;

    [Fact]
    public void TheSampleCharacter_IsBuffedAndDebuffed()
    {
        Assert.Equal(("100", "FF0000"), (Data.Current["stats_strength"], Data.Colors["stats_strength_color"]));
        Assert.Equal(("179", "9CFF85"), (Data.Current["stats_constitution"], Data.Colors["stats_constitution_color"]));
        Assert.Equal(("217", "9CFF85"), (Data.Current["stats_dexterity"], Data.Colors["stats_dexterity_color"]));
        Assert.Contains(Data.Effects, e => e.Seconds > 0);
        Assert.Equal((-20, 50, 57, 0), (Data.BuffOf("stats_strength"), Data.BuffOf("stats_constitution"),
            Data.BuffOf("stats_dexterity"), Data.BuffOf("stats_piety")));
        Assert.Equal(4, Data.Quickbars.Count);
    }

    [Fact]
    public void Playing_MovesTheBarsWithinTheirLimits()
    {
        var sim = new Simulation(Data);
        var seen = new Dictionary<string, HashSet<double>>();
        for (int i = 0; i < 4 * 180; i++)
        {
            var changed = sim.Step(0.25);
            var now = sim.Apply();
            foreach (string bar in changed.Where(c => c.StartsWith("summary_") || c.StartsWith("group_")))
            {
                double v = double.Parse(now.Current[bar]);
                Assert.InRange(v, 0, 100);
                if (!seen.TryGetValue(bar, out var values)) seen[bar] = values = new();
                values.Add(v);
            }
        }
        foreach (string bar in new[] { "summary_player_hits", "summary_player_power", "summary_player_end", "summary_target_hits", "group_health3" })
            Assert.True(seen[bar].Count > 10, bar);
        // A class without power and a dead member stay as they are.
        Assert.False(seen.ContainsKey("group_power1"));
        Assert.False(seen.ContainsKey("group_health6"));
    }

    [Fact]
    public void TheDebuff_RunsOutAndComesBack()
    {
        var sim = new Simulation(Data);
        for (int i = 0; i < 4 * 56; i++) sim.Step(0.25);
        var now = sim.Apply();
        // Second 56 is after the start of the second fight; before it the debuff had ended.
        Assert.Equal("120", now.Current["stats_strength"]);
        Assert.Equal(0, now.BuffOf("stats_strength"));
        Assert.Equal("FFFFFF", now.Colors["stats_strength_color"]);
        Assert.DoesNotContain(now.Effects, e => e.Icon == Data.Effects[^1].Icon);

        for (int i = 0; i < 4 * 45; i++) sim.Step(0.25);
        now = sim.Apply();
        Assert.Equal("100", now.Current["stats_strength"]);
        Assert.Contains(now.Effects, e => e.Icon == Data.Effects[^1].Icon);
    }

    [Fact]
    public void Playing_WritesIntoTheCombatTabOnly()
    {
        var sim = new Simulation(Data);
        bool said = false;
        for (int i = 0; i < 4 * 600; i++) said |= sim.Step(0.25).Contains(Simulation.LogChanged);
        var now = sim.Apply();
        Assert.True(said);
        Assert.Equal(100, now.Buffers["Combat"].Count);
        Assert.Contains(now.Buffers["Combat"], l => l.Contains("hits you for"));
        Assert.Same(Data.Buffers["chat"], now.Buffers["chat"]);
    }

    [Fact]
    public void AnEffect_SaysWhatItDoes()
    {
        var pkg = PackageLoader.Load(new Dictionary<string, byte[]> { ["a.xml"] = Encoding.UTF8.GetBytes("<Interface/>") });
        using var ctx = new RenderContext(pkg);
        Assert.Equal("Clear Horizon", ClientBars.EffectAt(ctx, 31.9)!.Name);
        var debuff = ClientBars.EffectAt(ctx, 32 * Data.Effects.Count - 1)!;
        Assert.Equal("Weaken Body", debuff.Name);
        Assert.Null(ClientBars.EffectAt(ctx, 32 * Data.Effects.Count));

        using var tip = Overlays.Tooltip(ctx, debuff);
        bool yellow = false;
        for (int y = 0; y < tip.Height; y++)
        for (int x = 0; x < tip.Width; x++) yellow |= tip.GetPixel(x, y) is { Red: > 200, Green: > 200, Blue: < 60 };
        Assert.True(yellow);
    }

    [Fact]
    public void Playing_LeavesTheSampleValuesAlone()
    {
        string before = Data.Current["summary_target_hits"];
        var sim = new Simulation(Data);
        for (int i = 0; i < 100; i++) sim.Step(0.25);
        Assert.Equal(before, Data.Current["summary_target_hits"]);
        Assert.Equal("8:11:51 AM", sim.Apply().Texts["time_of_day"][8..]);
    }

    [Fact]
    public void TheClientsBars_ArePartOfTheScreen()
    {
        var pkg = PackageLoader.Load(new Dictionary<string, byte[]> { ["a.xml"] = Encoding.UTF8.GetBytes("<Interface/>") });
        var places = DaocUiForge.Core.Model.ScreenLayout.Default(pkg, 1920, 1080);
        Assert.Equal(new[] { "quickbar", "quickbar2", "quickbar3", "quickbar4", "spelleffect" }, places.Select(p => p.WindowId));
        // The fourth belongs to Eden and is there on request.
        Assert.All(places, p => Assert.Equal(p.WindowId != "quickbar4", p.Open));
        Assert.Equal(places[2].Y + 50, places[3].Y);

        using var ctx = new RenderContext(pkg);
        using var bar = ClientWindows.Render(ctx, ClientWindows.Find(pkg, "quickbar")!);
        using var effects = ClientWindows.Render(ctx, ClientWindows.Find(pkg, "spelleffect")!);
        // Without the game's icons a placeholder stands in each slot, and an empty slot stays empty.
        Assert.True(bar!.GetPixel(33 + 16, 25).Alpha > 0);
        Assert.Equal(0, bar.GetPixel(33 + 33, 25).Alpha);
        Assert.Equal(32 * Data.Effects.Count, effects!.Width);
    }

    [Fact]
    public void TheArrowsOfAQuickbar_TurnItsPages()
    {
        var pkg = PackageLoader.Load(new Dictionary<string, byte[]> { ["a.xml"] = Encoding.UTF8.GetBytes("<Interface/>") });
        var win = ClientWindows.Find(pkg, "quickbar")!;
        Assert.Equal((-1, 1, 0, 0), (ClientBars.PageStep(win, 6, 25), ClientBars.PageStep(win, 25, 25),
            ClientBars.PageStep(win, 25, 4), ClientBars.PageStep(win, 50, 25)));
        Assert.Equal(0, ClientBars.PageStep(ClientBars.Effects, 25, 25));

        using var ctx = new RenderContext(pkg);
        byte Fifth(int page)
        {
            using var bmp = ClientWindows.Render(ctx, win, page)!;
            return bmp.GetPixel(33 + 4 * 34 + 16, 25).Alpha;
        }
        // The fifth slot is taken on the first page only.
        Assert.True(Fifth(0) > 0);
        Assert.Equal((0, 0), (Fifth(1), Fifth(ClientBars.Pages - 1)));
    }

    [Theory]
    [InlineData("Bonuses", "bonuses")]
    [InlineData("Realm", "realm")]
    [InlineData("Relic", "relic")]
    [InlineData("ToggleBonuses", null)]
    public void ThreeCommands_PrintIntoTheInfoWindow(string ev, string? command)
    {
        var button = new System.Xml.Linq.XElement("ButtonDef", new System.Xml.Linq.XElement("OnClickEvent", ev));
        Assert.Equal(command, DaocUiForge.Core.Model.WindowEvents.InfoCommand(button));
        if (command is "realm" or "relic") Assert.Contains("status", Data.With(texts: new Dictionary<string, string> { ["x"] = "y" }).Infos[command][0]);
    }
}
