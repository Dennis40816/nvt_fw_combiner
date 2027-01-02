using System.Xml.Linq;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>The global page has one notice, aligned columns and no placeholder interpreter/document actions.</summary>
    [Fact]
    public void GlobalScriptsStructureKeepsOneNoticeAndAlignedReadableColumns()
    {
        XDocument page = XDocument.Parse(ReadPresentationFile("Views/ScriptSettingsPage.axaml"));
        XElement root = Assert.Single(page.Root!.Elements());
        // The base has neither the 880px cap nor this title/notice/list-only sequence.
        Assert.Equal("{StaticResource NfcSettingsPageMaxWidth}", (string?)root.Attribute("MaxWidth"));
        Assert.Equal("Left", (string?)root.Attribute("HorizontalAlignment"));
        Assert.Equal(["Grid", "Border", "Border"], root.Elements().Select(element => element.Name.LocalName));
        XElement notice = Assert.Single(page.Descendants(), element => ((string?)element.Attribute("Classes"))?.Split(' ').Contains("statusNotice") == true);
        Assert.Equal("{Binding HasNotice}", (string?)notice.Attribute("IsVisible"));
        Assert.Contains(notice.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Notice}");
        // The base's three disabled placeholders and interpreter section violate these removal checks.
        Assert.DoesNotContain(page.Descendants().Attributes(), attribute => attribute.Value is
            "ScriptContractAction" or "PythonInterpreter" or "PythonBrowseAction" or "PowerShellInterpreter");
        XElement recovery = Assert.Single(notice.Descendants(), element => (string?)element.Attribute("Command") == "{Binding OpenInterpretersCommand}");
        Assert.Equal("{Binding CanRecoverInterpreter}", (string?)recovery.Attribute("IsVisible"));
        Assert.Contains("primary", (string?)recovery.Attribute("Classes"));
        Assert.DoesNotContain(page.Descendants().Attributes("IsEnabled"), attribute => attribute.Value == "False");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("IsEnabled") == "{Binding CanAdd}");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("IsEnabled") == "{Binding CanEdit}");

        XElement header = Assert.Single(page.Descendants(), element => element.Attributes().Any(attribute =>
            attribute.Name.LocalName == "Name" && attribute.Value == "ScriptTableHeader"));
        XElement rowTemplate = Assert.Single(page.Descendants(), element => (string?)element.Attribute("DataType") == "vm:ScriptGlobalRowViewModel");
        XElement row = Assert.Single(rowTemplate.Descendants(), element => element.Name.LocalName == "Grid");
        Assert.Equal((string?)header.Attribute("ColumnDefinitions"), (string?)row.Attribute("ColumnDefinitions"));
        Assert.Equal((string?)header.Attribute("ColumnSpacing"), (string?)row.Attribute("ColumnSpacing"));
        Assert.Equal((string?)header.Attribute("Margin"), (string?)row.Parent!.Attribute("Padding"));
        // The base uses 11px muted headers/detail and stretches the remove action.
        Assert.All(header.Elements(), heading =>
        {
            Assert.Equal("{DynamicResource NfcFontSize13}", (string?)heading.Attribute("FontSize"));
            Assert.Equal("{DynamicResource NfcTextSecondaryBrush}", (string?)heading.Attribute("Foreground"));
        });
        Assert.All(row.Elements().Where(element => (string?)element.Attribute("Grid.Column") is "3" or "4" or "5"),
            cell => Assert.Equal("Center", (string?)cell.Attribute("VerticalAlignment")));
        XElement detail = Assert.Single(row.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Detail}");
        Assert.Equal("{DynamicResource NfcFontSize13}", (string?)detail.Attribute("FontSize"));
        Assert.Equal("{DynamicResource NfcTextSecondaryBrush}", (string?)detail.Attribute("Foreground"));
    }

    /// <summary>The editor retains catalog metadata and adds only the approved language path controls.</summary>
    [Fact]
    public void ScriptInterpretersStructureRetainsMetadataAndAddsPathRecovery()
    {
        XDocument page = XDocument.Parse(ReadPresentationFile("Views/ScriptInterpretersPage.axaml"));
        Assert.DoesNotContain(page.Descendants(), element => element.Name.LocalName == "ComboBox");
        XElement[] inputs = [.. page.Descendants().Where(element => element.Name.LocalName == "TextBox")];
        Assert.Equal(2, inputs.Length);
        Assert.Equal(["{Binding PythonPath, Mode=TwoWay}", "{Binding PowerShellPath, Mode=TwoWay}"],
            inputs.Select(input => (string?)input.Attribute("Text")));
        Assert.All(inputs, input => Assert.Equal("{Binding Text.Automatic}", (string?)input.Attribute("PlaceholderText")));
        XElement[] icons = [.. page.Descendants().Where(element => ((string?)element.Attribute("Classes"))?.Contains("inlineEdit", StringComparison.Ordinal) == true)];
        Assert.Equal(4, icons.Length);
        Assert.Equal(["python-main", "python-main", "powershell-main", "powershell-main"], icons.Select(icon => (string?)icon.Attribute("Tag")));
        Assert.All(icons, icon =>
        {
            Assert.Equal("32", (string?)icon.Attribute("Width"));
            Assert.Null(icon.Attribute("Height"));
            Assert.Contains("actionIconButton", ((string?)icon.Attribute("Classes") ?? "").Split(' '));
            Assert.NotNull(icon.Attribute("ToolTip.Tip"));
        });
        _ = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Classes") == "statusNotice info");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("ItemsSource") == "{Binding Scripts.Interpreters}");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Name}");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Version}");
        Assert.DoesNotContain(page.Descendants().Attributes(), attribute => attribute.Value is "3.14" or "7.6");
        XElement[] grids = [.. page.Descendants().Where(element => element.Name.LocalName == "Grid" &&
            (string?)element.Attribute("ColumnDefinitions") == "200,*")];
        Assert.Equal(2, grids.Length);
        Assert.Equal((string?)grids[0].Attribute("ColumnDefinitions"), (string?)grids[1].Attribute("ColumnDefinitions"));
        Assert.Equal((string?)grids[0].Attribute("ColumnSpacing"), (string?)grids[1].Attribute("ColumnSpacing"));
        Assert.Equal((string?)grids[0].Attribute("Margin"), (string?)grids[1].Parent!.Attribute("Padding"));
    }

    /// <summary>Shared child styling owns indentation, selection fill and the single left selection bar.</summary>
    [Fact]
    public void SettingsChildRowsUseOneFlatSelectionStyleAndRemoveUnusedDocumentStyles()
    {
        string styles = ReadPresentationFile("Styles/MainWindowButtonStyles.axaml");
        string controls = ReadPresentationFile("Styles/MainWindowControlStyles.axaml");
        AssertCoreButtonIncludes();
        var pages = XDocument.Parse(ReadPresentationFile("Resources/MainWindowPageTemplates.axaml"));
        XElement[] children = [.. pages.Descendants().Where(element => element.Name.LocalName == "Button" &&
            ((string?)element.Attribute("Classes"))?.Split(' ').Contains("settingsChildItem") == true)];
        Assert.Equal(4, children.Length);
        Assert.All(children, button =>
        {
            AssertCoreRole(button, "actionGhost");
            Assert.Contains("flat", ((string?)button.Attribute("Classes") ?? "").Split(' '));
            Assert.NotNull(button.Attribute("Classes.active"));
            Assert.Equal("{StaticResource SettingsChildItemTemplate}", (string?)button.Attribute("ContentTemplate"));
        });
        Assert.DoesNotContain("configSelected", ReadPresentationFile("Resources/MainWindowPageTemplates.axaml"), StringComparison.Ordinal);
        Assert.DoesNotContain("textAction", ReadPresentationFile("Views/ScriptInterpretersPage.axaml"), StringComparison.Ordinal);
        Assert.Contains("NfcTextSecondaryBrush", ExtractStyle(controls, "TextBlock.settingsGroupLabel"), StringComparison.Ordinal);
    }
}
