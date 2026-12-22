using System.Xml.Linq;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Both workflow pages supply the same responsive header while retaining two-way mode bindings.</summary>
    [Fact]
    public void WorkflowModeSelectorsShareTheApprovedHeaderArrangement()
    {
        XDocument shell = XDocument.Parse(ReadPresentationFile("MainWindow.axaml"));
        XDocument workspace = XDocument.Parse(ReadPresentationFile("Views/MergeWorkspace.axaml"));
        XDocument shared = XDocument.Parse(ReadPresentationFile("Views/WorkflowPageHeader.axaml"));
        XElement replace = Assert.Single(shell.Descendants(), element => HasXamlName(element, "ReplacePageHeader"));
        XElement merge = Assert.Single(workspace.Descendants(), element => HasXamlName(element, "MergePageHeader"));
        Assert.Equal("WorkflowPageHeader", replace.Name.LocalName);
        Assert.Equal(replace.Name, merge.Name);
        Assert.Equal("{Binding SelectedReplaceMode, Mode=TwoWay}", (string?)replace.Attribute("SelectedMode"));
        Assert.Equal("{Binding SelectedMergeMode, Mode=TwoWay}", (string?)merge.Attribute("SelectedMode"));
        Assert.Equal("{Binding Text.MergeModeTooltip}", (string?)merge.Attribute("ModeTooltip"));
        Assert.All([merge, replace], element =>
            Assert.Equal("{Binding ModeEvidence}", (string?)element.Attribute("Evidence")));
        XElement layout = Assert.Single(shared.Descendants(), element => HasXamlName(element, "HeaderLayout"));
        Assert.Equal("*,Auto", (string?)layout.Attribute("ColumnDefinitions"));
        Assert.Equal("Auto,Auto", (string?)layout.Attribute("RowDefinitions"));
        XElement actions = Assert.Single(shared.Descendants(), element => HasXamlName(element, "HeaderActions"));
        Assert.Equal("Center", (string?)actions.Attribute("VerticalAlignment"));
        XElement mode = Assert.Single(shared.Descendants(), element => element.Name.LocalName == "ComboBox");
        Assert.Equal("158", (string?)mode.Attribute("Width"));
        Assert.Equal("{Binding SelectedMode, ElementName=Root, Mode=TwoWay}", (string?)mode.Attribute("SelectedItem"));
        XElement compact = Assert.Single(shared.Descendants(), element => element.Name.LocalName == "ContainerQuery");
        Assert.Equal("max-width:700", (string?)compact.Attribute("Query"));
        XElement compactActions = Assert.Single(compact.Elements(), element =>
            (string?)element.Attribute("Selector") == "Grid.workflowHeaderActions");
        foreach ((string property, string value) in new[] { ("Grid.Column", "0"), ("Grid.Row", "1"), ("Grid.ColumnSpan", "2"), ("HorizontalAlignment", "Right") })
        {
            Assert.Equal(value, (string?)Assert.Single(compactActions.Elements(), element =>
                (string?)element.Attribute("Property") == property).Attribute("Value"));
        }
    }

    /// <summary>Shell headers stay readable at compact width and vertically aligned while startup is running.</summary>
    [Fact]
    public void StartupPreparationHeaderCentersLabelsAndRightAlignsPercentage()
    {
        var shell = XDocument.Parse(ReadPresentationFile("MainWindow.axaml"));
        XElement host = Assert.Single(shell.Descendants(), element =>
            HasXamlName(element, "OptionalPreloadStatusHost"));
        XElement[] centeredElements =
        [
            Assert.Single(host.Descendants(), element =>
                (string?)element.Attribute("Text") ==
                "{ReflectionBinding $parent[Window].DataContext.Text.PreloadStatusTitle}"),
            Assert.Single(host.Descendants(), element =>
                (string?)element.Attribute("Text") == "{ReflectionBinding SummaryStage.PositionLabel}"),
            Assert.Single(host.Descendants(), element =>
                (string?)element.Attribute("Grid.Column") == "2" &&
                element.Name.LocalName == "StackPanel" &&
                (string?)element.Attribute("Orientation") == "Horizontal"),
            Assert.Single(host.Descendants(), element =>
                (string?)element.Attribute("Text") == "{ReflectionBinding SummaryStage.ProgressLabel}"),
        ];

        Assert.All(centeredElements, element =>
            Assert.Equal("Center", (string?)element.Attribute("VerticalAlignment")));
        XElement percentage = centeredElements[^1];
        Assert.Equal("44", (string?)percentage.Attribute("MinWidth"));
        Assert.Equal("Right", (string?)percentage.Attribute("TextAlignment"));
    }

}
