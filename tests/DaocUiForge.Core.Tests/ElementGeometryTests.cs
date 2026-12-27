using System.Xml.Linq;
using DaocUiForge.Core.Editing;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using DaocUiForge.Core.Render;
using SkiaSharp;
using Xunit;

namespace DaocUiForge.Tests;

/// <summary>
/// Dragging is checked against the renderer rather than against numbers: what
/// was moved by (dx, dy) has to come out moved by (dx, dy), whatever anchors it.
/// </summary>
public class ElementGeometryTests
{
    private static SKRect Place(XElement def)
    {
        var pkg = PackageLoader.Load(new Dictionary<string, byte[]> { ["a.xml"] = "<Interface/>"u8.ToArray() });
        using var ctx = new RenderContext(pkg);
        using var bmp = new SKBitmap(200, 100);
        using var canvas = new SKCanvas(bmp);
        return ElementRenderer.Render(canvas, ctx, def, 200, 100)!.Bounds;
    }

    private static XElement Def(string tag, string align) => XElement.Parse($"""
        <{tag}><Position><X>10</X><Y>12</Y></Position><Width>40</Width><Height>20</Height>
        <Alignment>{align}</Alignment></{tag}>
        """);

    [Theory]
    [InlineData("ImageAreaDef", "")]
    [InlineData("ImageAreaDef", "<TopLeft>true</TopLeft>")]
    [InlineData("ImageAreaDef", "<OffsetRight>true</OffsetRight>")]
    [InlineData("ImageAreaDef", "<TopLeft>true</TopLeft><OffsetRight>true</OffsetRight>")]
    [InlineData("ImageAreaDef", "<OffsetBottom>true</OffsetBottom><OffsetRight>true</OffsetRight>")]
    [InlineData("LabelDef", "<CenterHorizontally>true</CenterHorizontally>")]
    [InlineData("TabsDef", "")]
    public void AMove_ShowsOnScreenAsFarAsTheMouseWent(string tag, string align)
    {
        var def = Def(tag, align);
        var was = Place(def);

        ElementGeometry.MoveEdges(def, ElementGeometry.Read(def), 6, 4, 6, 4);

        was.Offset(6, 4);
        Assert.Equal(was, Place(def));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<OffsetRight>true</OffsetRight><OffsetBottom>true</OffsetBottom>")]
    [InlineData("<CenterHorizontally>true</CenterHorizontally>")]
    public void DraggingTheLowerRightCorner_PutsItWhereTheMouseIs(string align)
    {
        var def = Def("ImageAreaDef", align);
        var was = Place(def);

        ElementGeometry.MoveEdges(def, ElementGeometry.Read(def), 0, 0, 6, 4);

        var now = Place(def);
        Assert.Equal(was.Right + 6, now.Right);
        Assert.Equal(was.Bottom + 4, now.Bottom);
        if (!align.Contains("Center")) Assert.Equal((was.Left, was.Top), (now.Left, now.Top));
    }

    [Fact]
    public void AMoveBackToTheStart_LeavesTheXmlAsItWas()
    {
        var def = XElement.Parse("<LabelDef><Label>x</Label></LabelDef>");
        string was = def.ToString();

        ElementGeometry.MoveEdges(def, ElementGeometry.Read(def), 0, 0, 0, 0);

        Assert.Equal(was, def.ToString());
    }

    [Fact]
    public void ASize_NeverGoesBelowOnePixel()
    {
        var def = Def("ImageAreaDef", "");
        ElementGeometry.MoveEdges(def, ElementGeometry.Read(def), 0, 0, -500, -500);
        Assert.Equal((1d, 1d), (ElementGeometry.Read(def).W, ElementGeometry.Read(def).H));
    }

    [Fact]
    public void PasteInto_WithoutATarget_GoesToTheEndOfTheWindow()
    {
        var window = XElement.Parse("<WindowTemplate><LabelDef/><ButtonDef/></WindowTemplate>");
        var pasted = ElementEditor.PasteInto(window, null, XElement.Parse("<ImageAreaDef/>"));
        Assert.Same(pasted, window.Elements().Last());

        var empty = XElement.Parse("<WindowTemplate><Name>w</Name></WindowTemplate>");
        Assert.Same(empty, ElementEditor.PasteInto(empty, null, XElement.Parse("<LabelDef/>")).Parent);
    }
}
