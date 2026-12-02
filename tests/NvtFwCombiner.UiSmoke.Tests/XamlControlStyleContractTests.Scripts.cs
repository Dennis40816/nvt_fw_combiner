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
        Assert.Equal("880", (string?)root.Attribute("MaxWidth"));
        Assert.Equal("Left", (string?)root.Attribute("HorizontalAlignment"));
        Assert.Equal(["Grid", "Border", "Border"], root.Elements().Select(element => element.Name.LocalName));
        XElement notice = Assert.Single(page.Descendants(), element => ((string?)element.Attribute("Classes"))?.Split(' ').Contains("statusNotice") == true);
        Assert.Null(notice.Attribute("IsVisible"));
        Assert.Contains(notice.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Notice}");
        // The base's three disabled placeholders and interpreter section violate these removal checks.
        Assert.DoesNotContain(page.Descendants().Attributes(), attribute => attribute.Value is
            "ScriptContractAction" or "PythonInterpreter" or "PythonBrowseAction" or "PowerShellInterpreter" or "{Binding Text.Interpreters}");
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

    /// <summary>The interpreter surface renders only metadata, with no disabled settings controls.</summary>
    [Fact]
    public void ScriptInterpretersStructureContainsOnlyReadOnlyCatalogMetadata()
    {
        XDocument page = XDocument.Parse(ReadPresentationFile("Views/ScriptInterpretersPage.axaml"));
        // The base has no separate page, and its combined surface contains disabled path/browse controls.
        Assert.DoesNotContain(page.Descendants(), element => element.Name.LocalName is "Button" or "TextBox" or "ComboBox");
        Assert.Empty(page.Descendants().Attributes("IsEnabled"));
        _ = Assert.Single(page.Descendants(), element => (string?)element.Attribute("Classes") == "statusNotice info");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("ItemsSource") == "{Binding Interpreters}");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Name}");
        Assert.Contains(page.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Version}");
        Assert.DoesNotContain(page.Descendants().Attributes(), attribute => attribute.Value is "Python" or "PowerShell" or "3.14" or "7.6");
        XElement[] grids = [.. page.Descendants().Where(element => element.Name.LocalName == "Grid")];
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
        // The base has inline configSelected styles, no shared child role and an unused-after-removal textAction role.
        Assert.Contains("Padding\" Value=\"86,6,12,6", ExtractStyle(styles, "Button.settingsChildItem"), StringComparison.Ordinal);
        Assert.Contains("BorderThickness\" Value=\"2,0,0,0", ExtractStyle(styles, "Button.settingsChildItem"), StringComparison.Ordinal);
        string selected = ExtractStyle(styles, "Button.settingsChildItem.selected /template/ ContentPresenter#PART_ContentPresenter");
        Assert.Contains("NfcAccentSurfaceBrush", selected, StringComparison.Ordinal);
        Assert.Contains("NfcAccentBrush", selected, StringComparison.Ordinal);
        Assert.DoesNotContain("BorderThickness", selected, StringComparison.Ordinal);
        Assert.DoesNotContain("configSelected", ReadPresentationFile("Resources/MainWindowPageTemplates.axaml"), StringComparison.Ordinal);
        Assert.DoesNotContain("Button.textAction", styles, StringComparison.Ordinal);
        Assert.Contains("NfcTextSecondaryBrush", ExtractStyle(controls, "TextBlock.settingsGroupLabel"), StringComparison.Ordinal);
    }
}
