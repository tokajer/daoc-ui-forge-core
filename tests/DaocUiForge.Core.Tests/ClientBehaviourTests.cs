using System.Text;
using System.Xml.Linq;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Reference;
using DaocUiForge.Core.Render;
using SkiaSharp;
using Xunit;

namespace DaocUiForge.Tests;

/// <summary>What the client itself adds to a window: icons, trees, sliders, the chat.</summary>
public class ClientBehaviourTests
{
    private static Package Pkg(string body, params (string Path, byte[] Data)[] files)
    {
        var all = files.ToDictionary(f => f.Path, f => f.Data);
        all["a.xml"] = Encoding.UTF8.GetBytes($"<Interface>{body}</Interface>");
        return PackageLoader.Load(all);
    }

    private static byte[] Png(int w, int h, Action<SKBitmap> paint)
    {
        using var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(SKColors.Black);
        paint(bmp);
        using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static void Fill(SKBitmap b, int x, int y, int w, int h, SKColor c)
    {
        for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) b.SetPixel(i, j, c);
    }

    private static RenderedWindow Render(Package pkg, RenderOptions? opt = null, ReferenceData? data = null)
    {
        using var ctx = new RenderContext(pkg, opt, data);
        return WindowRenderer.Render(ctx, pkg.Windows[0]);
    }

    private static ReferenceData Texts(string key, string value) =>
        ReferenceData.Default.With(null, null, new Dictionary<string, string> { [key] = value });

    [Fact]
    public void AnIcon_IsACellOfItsSheetWithAFrame()
    {
        var pkg = Pkg("",
            ("icons/spl_100.bmp", Png(320, 320, b => Fill(b, 3 * 32, 2 * 32, 32, 32, SKColors.Lime))),
            ("icons/brdr_0.bmp", Png(320, 64, b => Fill(b, 32, 0, 32, 2, SKColors.Red))));
        using var ctx = new RenderContext(pkg);
        using var bmp = new SKBitmap(32, 32);
        using var canvas = new SKCanvas(bmp);

        Assert.True(GameIcon.Draw(canvas, ctx, "123,1", new SKRect(0, 0, 32, 32)));
        Assert.Equal(SKColors.Red, bmp.GetPixel(16, 0));
        Assert.Equal(SKColors.Lime, bmp.GetPixel(16, 16));
        Assert.False(GameIcon.Draw(canvas, ctx, "223", new SKRect(0, 0, 32, 32)));
        Assert.False(GameIcon.Draw(canvas, ctx, "99999", new SKRect(0, 0, 32, 32)));
    }

    [Fact]
    public void RowsWithoutHeight_ShareOnePlaceAndTheLastCoversThem()
    {
        // A list of pulsing spells: no font, line padding -12, icons of its own size.
        var pkg = Pkg("""
            <WindowTemplate><Name>w</Name><Width>34</Width><Height>34</Height>
              <ListBoxDef><Position><X>0</X><Y>13</Y></Position><Width>40</Width><Height>32</Height>
                <AdapterName>t</AdapterName><TemplateName>lt</TemplateName><IconTemplate></IconTemplate></ListBoxDef>
            </WindowTemplate>
            <ListBoxTemplate><Name>lt</Name><LinePadding>-12</LinePadding><CellPadding>1</CellPadding>
              <TextFont><Name></Name></TextFont><IconSize><X>32</X><Y>32</Y></IconSize></ListBoxTemplate>
            """,
            ("icons/spl_100.bmp", Png(320, 320, b =>
            {
                Fill(b, 0, 0, 32, 32, SKColors.Red);
                Fill(b, 32, 0, 32, 32, SKColors.Lime);
            })));
        using var list = Render(pkg, new RenderOptions(), Texts("t", "#100|a\n#100|b\n#101|c"));
        Assert.Equal(SKColors.Lime, list.Bitmap.GetPixel(1, 1));
        Assert.Equal(SKColors.Lime, list.Bitmap.GetPixel(32, 32));
        Assert.Equal(0, Assert.Single(list.Elements).HiddenRows);
    }

    private const string Tree = """
        <WindowTemplate><Name>w</Name><Width>200</Width><Height>54</Height>
          <TreeControlDef><Name>tree</Name><Width>200</Width><Height>54</Height><Adapter>t</Adapter>
            <TemplateName>tt</TemplateName><Column1Offset>0</Column1Offset><Column1Width>90</Column1Width></TreeControlDef>
        </WindowTemplate>
        <TreeControlTemplate><Name>tt</Name><IconTemplateName>ico</IconTemplateName><LinePadding>1</LinePadding></TreeControlTemplate>
        <ImageAreaTemplate><Name>ico</Name><Size><X>16</X><Y>16</Y></Size></ImageAreaTemplate>
        """;

    [Fact]
    public void ATree_ClosesAndScrolls()
    {
        var pkg = Pkg(Tree);
        var data = Texts("t", "First\n#1|a\n#1|b\nSecond\n#1|c");
        var opt = new RenderOptions();
        var def = pkg.Windows[0].Node.Element("TreeControlDef")!;

        using (var open = Render(pkg, opt, data))
        {
            var tree = Assert.Single(open.Elements);
            Assert.Equal(new[] { 0 }, tree.Groups.Select(g => g.Group));
            Assert.Equal(0, tree.GroupAt(5, 5));
            Assert.Null(tree.GroupAt(5, 30));
            Assert.True(tree.HiddenRows > 0);
        }

        opt.Toggled.Add((def, 0));
        using (var closed = Render(pkg, opt, data))
            Assert.Equal(new[] { 0, 1 }, closed.Elements[0].Groups.Select(g => g.Group));

        opt.Toggled.Clear();
        opt.Scrolled[def] = 99;
        using var end = Render(pkg, opt, data);
        Assert.Equal(new[] { 1 }, end.Elements[0].Groups.Select(g => g.Group));
    }

    [Fact]
    public void AVerticalSlider_IsAsWideAsItsKnobAndCountsItsTicks()
    {
        var pkg = Pkg("""
            <WindowTemplate><Name>w</Name><Width>40</Width><Height>138</Height>
              <VerticalSliderDef><Name>s</Name><Height>138</Height><Numticks>101</Numticks><TemplateName>vs</TemplateName></VerticalSliderDef>
            </WindowTemplate>
            <VerticalSliderTemplate><Name>vs</Name><ImageAreaTemplate>knob</ImageAreaTemplate></VerticalSliderTemplate>
            <ImageAreaTemplate><Name>knob</Name><Size><X>16</X><Y>16</Y></Size></ImageAreaTemplate>
            """);
        using var ctx = new RenderContext(pkg);
        using var res = WindowRenderer.Render(ctx, pkg.Windows[0]);
        var slider = Assert.Single(res.Elements);

        Assert.Equal(16, slider.Bounds.Width);
        Assert.Equal(0, ElementRenderer.SliderTick(ctx, slider, 8, 0));
        Assert.Equal(50, ElementRenderer.SliderTick(ctx, slider, 8, 69));
        Assert.Equal(100, ElementRenderer.SliderTick(ctx, slider, 8, 138));
    }

    [Fact]
    public void TheWindowAlpha_FadesPicturesButNotText()
    {
        var pkg = Pkg("""
            <WindowTemplate><Name>w</Name><Width>10</Width><Height>10</Height>
              <ImageAreaDef><Name>i</Name><Width>10</Width><Height>10</Height><TemplateName>red</TemplateName></ImageAreaDef>
            </WindowTemplate>
            <Texture><Name>tex</Name><File>tex.png</File></Texture>
            <ImageAreaTemplate><Name>red</Name><Texture><TextureName>tex</TextureName><TopLeft><X>0</X><Y>0</Y></TopLeft></Texture>
              <Size><X>10</X><Y>10</Y></Size></ImageAreaTemplate>
            """, ("tex.png", Png(10, 10, b => b.Erase(SKColors.Red))));

        using var full = Render(pkg);
        using var half = Render(pkg, new RenderOptions { Look = new WindowLook(WindowAlpha: 50) });
        using var text = Render(pkg, new RenderOptions { Look = new WindowLook(FontAlpha: 50) });

        Assert.Equal(255, full.Bitmap.GetPixel(5, 5).Alpha);
        Assert.InRange(half.Bitmap.GetPixel(5, 5).Alpha, 120, 135);
        Assert.Equal(255, text.Bitmap.GetPixel(5, 5).Alpha);
    }

    [Theory]
    [InlineData(100, 58)] // another tab is open, the first one has 58
    [InlineData(58, 58)]
    [InlineData(58, null)]
    public void AChatWindow_KeepsTheAlphaOfItsFirstTab(int openTab, int? firstTab)
    {
        var pkg = Pkg("""
            <WindowTemplate><Name>chat</Name><Width>10</Width><Height>10</Height>
              <TabName>Main</TabName>
              <ImageAreaDef><Name>i</Name><Width>10</Width><Height>10</Height><TemplateName>red</TemplateName></ImageAreaDef>
            </WindowTemplate>
            <Texture><Name>tex</Name><File>tex.png</File></Texture>
            <ImageAreaTemplate><Name>red</Name><Texture><TextureName>tex</TextureName><TopLeft><X>0</X><Y>0</Y></TopLeft></Texture>
              <Size><X>10</X><Y>10</Y></Size></ImageAreaTemplate>
            """, ("tex.png", Png(10, 10, b => b.Erase(SKColors.Red))));

        using var r = Render(pkg, new RenderOptions
        {
            Look = new WindowLook(WindowAlpha: openTab), ChatWindowAlpha = firstTab, ShowNativeTabs = false,
        });

        Assert.InRange(r.Bitmap.GetPixel(5, 5).Alpha, 145, 150);
    }

    private const string Chat = """
        <WindowTemplate><Name>chat</Name><Width>300</Width><Height>120</Height>
          <ChatControlDef><Name>log</Name><Position><X>0</X><Y>20</Y></Position><Width>300</Width><Height>50</Height></ChatControlDef>
          <EditBoxDef><Name>in</Name><ControlId>1001</ControlId><Width>200</Width><Height>16</Height></EditBoxDef>
        </WindowTemplate>
        """;

    [Fact]
    public void TheChat_ScrollsAndLosesItsInputInASeparateWindow()
    {
        var pkg = Pkg(Chat);
        using var main = Render(pkg);
        using var longer = Render(pkg, new RenderOptions { ChatLines = Enumerable.Repeat("x", 40).ToList() });
        using var other = Render(pkg, new RenderOptions { ChatInput = false });

        RenderedElement Log(RenderedWindow w) => w.Elements.Single(e => e.Tag == "ChatControlDef");
        Assert.True(Log(longer).HiddenRows >= Log(main).HiddenRows + 35);
        Assert.True(Log(other).Bounds.Height > Log(main).Bounds.Height);
        Assert.True(main.Elements.Single(e => e.Tag == "EditBoxDef").Visible);
        Assert.False(other.Elements.Single(e => e.Tag == "EditBoxDef").Visible);
    }

    [Fact]
    public void TheEmoticons_SayTheirLineExceptTheRiders()
    {
        XElement Button(string window, int id) => XElement.Parse(
            $"<WindowTemplate><Name>{window}</Name><ButtonDef><ControlId>{id}</ControlId></ButtonDef></WindowTemplate>").Element("ButtonDef")!;

        Assert.False(string.IsNullOrEmpty(ClientData.EmoteOf(Button("emoticon_window", 1000))));
        Assert.False(ClientData.IsRiderEmote(Button("emoticon_window", 1047)));
        Assert.True(ClientData.IsRiderEmote(Button("emoticon_window", 1048)));
        Assert.Null(ClientData.EmoteOf(Button("emoticon_window", 1048)));
        Assert.Null(ClientData.EmoteOf(Button("options", 1000)));
    }
}
