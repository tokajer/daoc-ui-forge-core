using System.Text;
using System.Xml.Linq;
using DaocUiForge.Core.Ingest;
using DaocUiForge.Core.Model;
using Xunit;

namespace DaocUiForge.Tests;

public class WindowEventsTests
{
    private static Package Pkg(params string[] windows) => PackageLoader.Load(new Dictionary<string, byte[]>
    {
        ["a.xml"] = Encoding.UTF8.GetBytes("<Interface>" + string.Concat(windows.Select(w =>
            $"<WindowTemplate><Name>{w}</Name></WindowTemplate>")) + "</Interface>"),
    });

    [Theory]
    [InlineData("ToggleCustom4", "custom4_window")]
    [InlineData("ToggleCustom14", "custom14_window")]
    [InlineData("ToggleInterfaceElements", "interface_elements_window")]
    [InlineData("ToggleCommandWindow", "command")]
    [InlineData("ToggleJournal", "new_quest_journal")]
    [InlineData("ShowKeyboardConfig", "key_config")]
    [InlineData("ToggleFloatLevelXP", "float_level_exp_window")]
    [InlineData("Help", "help")]
    [InlineData("Community", "community")]
    public void AnEvent_LeadsToItsWindow(string ev, string window)
    {
        var pkg = Pkg("custom4_window", "custom14_window", "interface_elements_window", "command", "quest",
            "new_quest_journal", "key_config", "float_level_exp_window", "help", "community", "group_options_window");
        var def = XElement.Parse($"<ButtonDef><OnClickEvent>{ev}</OnClickEvent></ButtonDef>");
        Assert.Equal(window, WindowEvents.Target(pkg, def)?.Id);
    }

    [Theory]
    [InlineData("ToggleCustom4", "custom4_window")]
    [InlineData("HideCustom4", "custom4_window")]
    [InlineData("Sprint", null)]
    public void AnEvent_LeadsToItsWindowByNameAlone(string ev, string? window) =>
        Assert.Equal(window, WindowEvents.Target(Pkg("custom4_window", "help"), ev)?.Id);

    [Fact]
    public void WhatOpensNothing_HasNoTarget()
    {
        var pkg = Pkg("help");
        Assert.Null(WindowEvents.Target(pkg, XElement.Parse("<ButtonDef><OnClickEvent>Sprint</OnClickEvent></ButtonDef>")));
        Assert.Null(WindowEvents.Target(pkg, XElement.Parse("<ButtonDef><Label>x</Label></ButtonDef>")));
    }

    [Fact]
    public void AnActionNamedAfterItsOwnWindow_DoesNotCloseIt()
    {
        var pkg = Pkg("train");
        var button = XElement.Parse("<ButtonDef><OnClickEvent>Train</OnClickEvent></ButtonDef>");
        Assert.Equal("train", WindowEvents.Target(pkg, button)?.Id);

        pkg.Windows[0].Node.Add(button);
        Assert.Null(WindowEvents.Target(pkg, pkg.Windows[0].Node.Element("ButtonDef")!));
    }

    [Fact]
    public void TheIndexIcons_AreKnownByTheirControlId()
    {
        var pkg = Pkg("stats_index", "stats_spells");
        pkg.Windows.First(w => w.Id == "stats_index").Node.Add(
            XElement.Parse("<CheckBoxDef><ControlId>1004</ControlId></CheckBoxDef>"));
        var icon = pkg.Windows.First(w => w.Id == "stats_index").Node.Element("CheckBoxDef")!;

        Assert.Equal("stats_spells", WindowEvents.Target(pkg, icon)?.Id);
        Assert.Null(WindowEvents.Target(pkg, XElement.Parse("<CheckBoxDef><ControlId>1004</ControlId></CheckBoxDef>")));
    }

    [Theory]
    [InlineData("stats_attributes_window", "1000", "command")]
    [InlineData("stats_attributes_window", "1001", "options_window")]
    [InlineData("stats_group_window", "1002", "minigroup_window")]
    [InlineData("stats_group_window", "1001", null)]
    public void AButtonWithoutAnEvent_IsKnownByItsControlId(string window, string id, string? target)
    {
        var pkg = Pkg(window, "command", "options_window", "minigroup_window");
        var node = pkg.Windows.First(w => w.Id == window).Node;
        node.Add(XElement.Parse($"<ButtonDef><ControlId>{id}</ControlId><OnClickEvent></OnClickEvent></ButtonDef>"));
        Assert.Equal(target, WindowEvents.Target(pkg, node.Element("ButtonDef")!)?.Id);
    }

    [Theory]
    [InlineData("<ButtonDef><Label>CANCEL</Label></ButtonDef>", true)]
    [InlineData("<ButtonDef><Label>Craft</Label></ButtonDef>", false)]
    [InlineData("<LabelDef><Label>OK</Label></LabelDef>", false)]
    public void AcceptAndCancel_CloseTheirWindow(string xml, bool closes) =>
        Assert.Equal(closes, WindowEvents.Closes(XElement.Parse(xml)));

    [Fact]
    public void ARightClick_OpensTheMenuOfTheWindow()
    {
        var pkg = Pkg("default_context", "chat_context", "main_chat_context", "context_font_size");
        var chat = XElement.Parse("<WindowTemplate><ContextTemplateName>chat_context</ContextTemplateName></WindowTemplate>");

        Assert.Equal("main_chat_context", WindowEvents.ContextMenu(pkg, chat, true)?.Id);
        Assert.Equal("chat_context", WindowEvents.ContextMenu(pkg, chat, false)?.Id);
        Assert.Equal("default_context", WindowEvents.ContextMenu(pkg, new XElement("WindowTemplate"), false)?.Id);
        Assert.Equal("context_font_size", WindowEvents.SubMenu(pkg, XElement.Parse("<ButtonDef><ControlId>1003</ControlId></ButtonDef>"))?.Id);
        Assert.Null(WindowEvents.SubMenu(pkg, XElement.Parse("<ButtonDef><ControlId>1004</ControlId></ButtonDef>")));
    }

    [Fact]
    public void OldWindows_NameTheirSuccessor()
    {
        Assert.Equal("training_window", WindowEvents.ReplacedBy("train"));
        Assert.Equal("new_quest_journal", WindowEvents.ReplacedBy("Quest"));
        Assert.Null(WindowEvents.ReplacedBy("training_window"));
    }
}
