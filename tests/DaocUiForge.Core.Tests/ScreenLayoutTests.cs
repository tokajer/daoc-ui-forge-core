using System.Text;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;
using Xunit;

namespace DaocUiForge.Tests;

public class ScreenLayoutTests
{
    private static Package Pkg(params (string Id, int W, int H, string Body)[] windows) =>
        PackageLoader.Load(new Dictionary<string, byte[]>
        {
            ["a.xml"] = Encoding.UTF8.GetBytes("<Interface>" + string.Concat(windows.Select(w =>
                $"<WindowTemplate><Name>{w.Id}</Name><Width>{w.W}</Width><Height>{w.H}</Height>{w.Body}</WindowTemplate>"))
                + "</Interface>"),
        });

    private static ScreenLayout.Place One(string ini, string id, string screen = "1920x1080") =>
        Assert.Single(ScreenLayout.Parse(Pkg((id, 100, 100, "")), $"[Panels-{screen}]\n" + ini, 1920, 1080));

    [Theory]
    [InlineData("CharInfo=11,22,1,68,100,0", "summary", true)]
    [InlineData("CharInfo=11,22,0,68,100,0", "summary", false)]
    [InlineData("Compass=11,22,0,1,100", "compass", true)]
    [InlineData("Custom2=11,22,100,100,1", "custom2_window", true)]
    [InlineData("Custom2=11,22,100,100,0", "custom2_window", false)]
    [InlineData("MapWindow=11,22,68,100,1,1,0", "map_window", true)]
    [InlineData("LagMeter=11,22,1,100,0,100", "performance", true)]
    [InlineData("FloatChampXP=11,22,1,100,100", "float_champ_exp_window", true)]
    [InlineData("Merchant=11,22,100,100", "merchant", false)]
    [InlineData("Help=1,11,22,545,305,100,100", "help", false)]
    public void APanel_IsReadWithItsWindowPlaceAndState(string line, string window, bool open)
    {
        var p = One(line, window);
        Assert.Equal((window, 11, 22, open), (p.WindowId, p.X, p.Y, p.Open));
    }

    [Theory]
    [InlineData("CharInfo=11,22,1,68,90,0", "summary", 68, 90)]
    [InlineData("Custom2=11,22,68,90,1", "custom2_window", 68, 90)]
    [InlineData("Help=1,11,22,545,305,68,90", "help", 68, 90)]
    [InlineData("MiniConc=11,22,1,68,128,211,90", "concentration", 68, 90)]
    public void APanel_KeepsItsTransparencies(string line, string window, int alpha, int font)
    {
        var look = Assert.Single(One(line, window).Looks!);
        Assert.Equal((alpha, font), (look.WindowAlpha, look.FontAlpha));
    }

    [Fact]
    public void TheQuiver_HasItsSizeAtTheEnd()
    {
        var pkg = Pkg(("quiver", 100, 100, "<ResizeableHeight>5</ResizeableHeight>"));
        var p = Assert.Single(ScreenLayout.Parse(pkg, "[Panels-1920x1080]\nQuiver=28,466,100,100,0,128,119", 1920, 1080));
        Assert.Equal((100, 119), p.Size);
    }

    [Fact]
    public void TheStatsPage_OpensBelowTheIndex()
    {
        var pkg = Pkg(("stats_index", 192, 28, ""), ("stats_inventory", 192, 400, ""), ("stats_spells", 192, 400, ""));
        var places = ScreenLayout.Parse(pkg, "[Panels-1920x1080]\nStats=1728,0,1,4,68", 1920, 1080);

        Assert.Equal(new[] { "stats_index", "stats_spells" }, places.Where(p => p.Open).Select(p => p.WindowId));
        Assert.Equal(28, places.Single(p => p.WindowId == "stats_spells").Y);
    }

    [Fact]
    public void ChatsAtOnePlace_AreTabsOfOneWindow()
    {
        var places = ScreenLayout.Parse(Pkg(("chat", 350, 200, "")), """
            [Panels-2560x1440]
            ChatWindow0=Main,0,1211,759,224,58,100,11,1,0,1
            ChatWindow1=Group,0,1211,759,224,58,100,12,0,0,0
            ChatWindow3=Combat,0,1006,764,204,38,100,12,1,0,1
            """, 1920, 1080);

        Assert.Equal(2, places.Count);
        Assert.Equal(new[] { "Main", "Group" }, places[0].Tabs);
        Assert.Equal((0, 908, (569, 168)), (places[0].X, places[0].Y, places[0].Size!.Value));
        Assert.Equal(new[] { "Combat" }, places[1].Tabs);
        Assert.Equal(new WindowLook(58, 100, 12), places[0].Looks![1]);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]            // corner stays a corner
    [InlineData(2460, 1340, 1820, 980)] // so does the opposite one
    [InlineData(1230, 1000, 910, 640)]  // the middle stays the middle
    public void AnotherScreenSize_KeepsTheArrangement(int x, int y, int toX, int toY)
    {
        var p = One($"CharInfo={x},{y},1", "summary", "2560x1440");
        Assert.Equal((toX, toY), (p.X, p.Y));
    }

    [Fact]
    public void TheReference_OpensTheIndexAndBothChats()
    {
        var pkg = Pkg(("chat", 350, 200, ""), ("stats_index", 192, 28, ""), ("mini_group", 100, 100, ""));
        var places = ScreenLayout.Default(pkg, 1920, 1080);

        Assert.Equal(new[] { "chat", "chat", "stats_index", "quickbar", "quickbar2", "quickbar3", "spelleffect" }, places.Where(p => p.Open).Select(p => p.WindowId));
        Assert.Equal(1920 - 192, places.Single(p => p.WindowId == "stats_index").X);
        Assert.False(places.Single(p => p.WindowId == "mini_group").Open);
    }

    [Fact]
    public void OnlyAResizableAxis_TakesTheStoredSize()
    {
        var pkg = Pkg(("concentration", 128, 118, "<ResizeableHeight>5</ResizeableHeight>"));
        var p = Assert.Single(ScreenLayout.Parse(pkg, "[Panels-1920x1080]\nMiniConc=5,5,1,68,200,211,100", 1920, 1080));
        Assert.Equal((128, 211), p.Size);
    }

    [Theory]
    [InlineData(300, 250)]
    [InlineData(100, 60)]
    public void AResizedWindow_TakesGrowingElementsAlong(int w, int h)
    {
        var pkg = Pkg(("chat2", 200, 100, """
            <TextAreaDef><Position><X>10</X><Y>10</Y></Position><Width>150</Width><Height>70</Height>
            <Alignment><GrowWidth>true</GrowWidth><GrowHeight>true</GrowHeight></Alignment></TextAreaDef>
            """));
        using var ctx = new RenderContext(pkg);
        using var r = WindowRenderer.Render(ctx, pkg.Windows[0], (w, h));

        Assert.Equal((w, h), ((int)r.DeclaredWidth, (int)r.DeclaredHeight));
        var b = Assert.Single(r.Elements).Bounds;
        Assert.Equal((150 + w - 200, 70 + h - 100), ((int)b.Width, (int)b.Height));
    }
}
