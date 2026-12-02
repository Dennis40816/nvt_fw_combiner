using System.Xml.Linq;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Mode selectors display product wording without exposing canonical workflow ids.</summary>
    [Fact]
    public void CompositionModeSelectorsUseDisplayOnlyProductNames()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        Assert.Equal("standard-merge", ExperienceIds.StandardMerge);
        Assert.Equal("general-merge", ExperienceIds.GeneralMerge);
        Assert.Equal("Standard", WorkflowModeDisplayConverters.GetDisplayName(ExperienceIds.StandardMerge));
        Assert.Equal("Customized", WorkflowModeDisplayConverters.GetDisplayName(ExperienceIds.GeneralMerge));
        string merge = ReadPresentationFile("Views/MergeWorkspace.axaml");
        Assert.DoesNotContain("WorkflowModeDisplayConverters.DisplayName", shell + merge, StringComparison.Ordinal);
        string header = ReadPresentationFile("Views/WorkflowPageHeader.axaml");
        Assert.Equal(1, header.Split("WorkflowModeDisplayConverters.DisplayName", StringSplitOptions.None).Length - 1);
    }

    /// <summary>Both mismatch kinds use the one shell toast with explicit actions.</summary>
    [Fact]
    public void FirmwareMismatchUsesSharedAccessibleNoticeSurface()
    {
        XDocument notice = XDocument.Parse(ReadPresentationFile("Views/ToastCard.axaml"));
        // The former inline bar used its own notice surface, which pushed the page down.
        XElement surface = Assert.Single(notice.Descendants(), element =>
            (string?)element.Attribute("Classes") == "toastSurface");
        Assert.Equal("460", (string?)surface.Attribute("MaxWidth"));
        Assert.Equal("{Binding AccessibleName}", (string?)surface.Attribute("AutomationProperties.Name"));
        Assert.Equal("Polite", (string?)surface.Attribute("AutomationProperties.LiveSetting"));
        Assert.Equal("Continue", (string?)notice.Root!.Attribute("KeyboardNavigation.TabNavigation"));
        XElement cancel = Assert.Single(notice.Descendants(), element =>
            (string?)element.Attribute("Command") == "{Binding DismissCommand}");
        XElement accept = Assert.Single(notice.Descendants(), element =>
            (string?)element.Attribute("Command") == "{Binding AcceptCommand}");
        Assert.Equal("semanticAction secondary", (string?)cancel.Attribute("Classes"));
        Assert.Equal("semanticAction primary", (string?)accept.Attribute("Classes"));
        Assert.NotNull(cancel.Attribute("AutomationProperties.Name"));
        Assert.NotNull(accept.Attribute("AutomationProperties.Name"));
        Assert.Null(cancel.Attribute("ToolTip.Tip"));
        Assert.Null(accept.Attribute("ToolTip.Tip"));
    }

    /// <summary>Neither workflow may introduce a second waiting toast or revive a modal host.</summary>
    [Fact]
    public void FirmwareMismatchHasExactlyOneSharedToast()
    {
        string[] surfaces = ["MainWindow.axaml", "Views/MergeWorkspace.axaml", "Resources/MainWindowWorkflowTemplates.axaml"];
        // The old host has zero shared shells; a per-kind or per-workflow copy makes this exceed one.
        Assert.Equal(1, surfaces.Sum(path => XDocument.Parse(ReadPresentationFile(path))
            .Descendants().Count(element => element.Name.LocalName == "ToastCard")));
        string shell = ReadPresentationFile("MainWindow.axaml");
        string lazyLoading = ReadPresentationFile("MainWindow.axaml.cs");
        Assert.DoesNotContain("FirmwareIcMismatchModal", shell + lazyLoading, StringComparison.Ordinal);
        Assert.DoesNotContain("FirmwareNumberMismatchModal", shell + lazyLoading, StringComparison.Ordinal);
    }

    /// <summary>Keeps the vertical action rail compact, left-expanding, accessible, and free of hover popups.</summary>
    [Fact]
    public void BuildActionsUseExpandableAccessibleRailStyleWithoutTooltips()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string replaceSelection = ReadPresentationFile("Views/ReplaceSelectionModal.axaml");
        string actions = ReadPresentationFile("Views/BuildActions.axaml");
        string styles = ReadPresentationFile("Styles/MainWindowButtonStyles.axaml");
        string railAction = ExtractStyle(styles, "Button.railAction");
        string railPresenter = ExtractStyle(
            styles,
            "Button.railAction /template/ ContentPresenter#PART_ContentPresenter");
        string primaryAction = ExtractStyle(styles, "Button.primaryRailAction");
        string actionLabel = ExtractStyle(styles, "TextBlock.railActionLabel");
        string focusPresenter = ExtractStyle(
            styles,
            "Button.railAction:focus-visible /template/ ContentPresenter#PART_ContentPresenter");
        string reducedMotionAction = ExtractStyle(styles, "Button.railAction.reducedMotion");
        string reducedMotionPresenter = ExtractStyle(
            styles,
            "Button.railAction.reducedMotion /template/ ContentPresenter#PART_ContentPresenter");
        string reducedMotionLabel = ExtractStyle(
            styles,
            "Button.railAction.reducedMotion TextBlock.railActionLabel");
        string expandedRailAction = ExtractStyle(styles, "Button.railAction:pointerover");
        string focusedRailAction = ExtractStyle(styles, "Button.railAction:focus-visible");
        string primaryHover = ExtractStyle(styles, "Button.primary:pointerover");
        string primaryHoverPresenter = ExtractStyle(
            styles,
            "Button.primary:pointerover /template/ ContentPresenter#PART_ContentPresenter");
        string primaryPresenter = ExtractStyle(
            styles,
            "Button.primary /template/ ContentPresenter#PART_ContentPresenter");
        string primaryText = ExtractStyle(styles, "Button.primary TextBlock");
        string primaryRailText = ExtractStyle(styles, "Button.primaryRailAction TextBlock");
        string railIconSlot = ExtractStyle(styles, "Border.railActionIconSlot");
        string railIcon = ExtractStyle(styles, "Path.railActionIcon");
        string outputRailIcon = ExtractStyle(styles, "Button.outputRailAction Path.railActionIcon");
        string primaryRailIcon = ExtractStyle(styles, "Button.primaryRailAction Path.railActionIcon");
        string primaryRailPressed = ExtractStyle(
            styles,
            "Button.primaryRailAction:pressed /template/ ContentPresenter#PART_ContentPresenter");
        string primaryRailHoverIcon = ExtractStyle(
            styles,
            "Button.primaryRailAction:pointerover Path.railActionIcon");
        string primaryRailPressedIcon = ExtractStyle(
            styles,
            "Button.primaryRailAction:pressed Path.railActionIcon");
        string primaryRailFocus = ExtractStyle(
            styles,
            "Button.primaryRailAction:focus-visible /template/ ContentPresenter#PART_ContentPresenter");

        Assert.Contains("Width\" Value=\"44\"", railAction, StringComparison.Ordinal);
        Assert.Contains("Height\" Value=\"44\"", railAction, StringComparison.Ordinal);
        Assert.Contains("ClipToBounds\" Value=\"True\"", railAction, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment\" Value=\"Right\"", railAction, StringComparison.Ordinal);
        Assert.Contains("HorizontalContentAlignment\" Value=\"Stretch\"", railAction, StringComparison.Ordinal);
        Assert.Contains("DoubleTransition Property=\"Width\" Duration=\"0:0:0.16\"", railAction, StringComparison.Ordinal);
        Assert.Contains("NfcAccentSurfaceBrush", primaryAction, StringComparison.Ordinal);
        Assert.Contains("NfcAccentBorderLightBrush", primaryAction, StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush", primaryAction, StringComparison.Ordinal);
        Assert.Contains("BrushTransition Property=\"Background\" Duration=\"0:0:0.12\"", railPresenter, StringComparison.Ordinal);
        Assert.Contains("BrushTransition Property=\"BorderBrush\" Duration=\"0:0:0.12\"", railPresenter, StringComparison.Ordinal);
        Assert.Contains("Opacity\" Value=\"0\"", actionLabel, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment\" Value=\"Center\"", actionLabel, StringComparison.Ordinal);
        Assert.Contains("Margin\" Value=\"16,0,10,0\"", actionLabel, StringComparison.Ordinal);
        Assert.Contains("DoubleTransition Property=\"Opacity\" Duration=\"0:0:0.12\"", actionLabel, StringComparison.Ordinal);
        Assert.Contains("Width\" Value=\"136\"", expandedRailAction, StringComparison.Ordinal);
        Assert.Contains("Width\" Value=\"136\"", focusedRailAction, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Button.outputRailAction:pointerover\"", styles, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Button.buildRailAction:pointerover\"", styles, StringComparison.Ordinal);
        _ = ExtractStyle(styles, "Button.railAction:pointerover TextBlock.railActionLabel");
        _ = ExtractStyle(styles, "Button.railAction:focus-visible TextBlock.railActionLabel");
        Assert.Contains("BorderThickness\" Value=\"2\"", focusPresenter, StringComparison.Ordinal);
        Assert.Contains("Transitions\" Value=\"{x:Null}\"", reducedMotionAction, StringComparison.Ordinal);
        Assert.Contains("Transitions\" Value=\"{x:Null}\"", reducedMotionPresenter, StringComparison.Ordinal);
        Assert.Contains("Transitions\" Value=\"{x:Null}\"", reducedMotionLabel, StringComparison.Ordinal);
        Assert.Contains("NfcSurfaceBrush", primaryHover, StringComparison.Ordinal);
        Assert.Contains("NfcAccentBrush", primaryHoverPresenter, StringComparison.Ordinal);
        Assert.Contains("TextElement.Foreground\" Value=\"{DynamicResource NfcAccentStrongBrush}", primaryPresenter, StringComparison.Ordinal);
        Assert.Contains("TextElement.Foreground\" Value=\"{DynamicResource NfcSurfaceBrush}", primaryHoverPresenter, StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush", primaryText, StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush", primaryRailText, StringComparison.Ordinal);
        Assert.Contains("Width\" Value=\"44\"", railIconSlot, StringComparison.Ordinal);
        Assert.Contains("Height\" Value=\"44\"", railIconSlot, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment\" Value=\"Center\"", railIconSlot, StringComparison.Ordinal);
        Assert.Contains("VerticalAlignment\" Value=\"Center\"", railIconSlot, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment\" Value=\"Center\"", railIcon, StringComparison.Ordinal);
        Assert.Contains("VerticalAlignment\" Value=\"Center\"", railIcon, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin", railIcon, StringComparison.Ordinal);
        Assert.Contains("Stretch\" Value=\"Uniform\"", railIcon, StringComparison.Ordinal);
        Assert.Contains("StrokeThickness\" Value=\"1.8\"", railIcon, StringComparison.Ordinal);
        Assert.Contains("Fill\" Value=\"{DynamicResource NfcTextBrush}\"", outputRailIcon, StringComparison.Ordinal);
        Assert.Contains("Stroke\" Value=\"Transparent\"", outputRailIcon, StringComparison.Ordinal);
        Assert.Contains("Fill\" Value=\"{DynamicResource NfcAccentStrongBrush}\"", primaryRailIcon, StringComparison.Ordinal);
        Assert.Contains("Stroke\" Value=\"Transparent\"", primaryRailIcon, StringComparison.Ordinal);
        Assert.Contains("Fill\" Value=\"{DynamicResource NfcSurfaceBrush}\"", primaryRailHoverIcon, StringComparison.Ordinal);
        Assert.Contains("Fill\" Value=\"{DynamicResource NfcSurfaceBrush}\"", primaryRailPressedIcon, StringComparison.Ordinal);
        Assert.Contains("BorderBrush\" Value=\"{DynamicResource NfcAccentStrongBrush}\"", primaryRailPressed, StringComparison.Ordinal);
        Assert.Contains("TextElement.Foreground\" Value=\"{DynamicResource NfcSurfaceBrush}\"", primaryRailPressed, StringComparison.Ordinal);
        Assert.Contains("BorderBrush\" Value=\"{DynamicResource NfcAccentStrongBrush}\"", primaryRailFocus, StringComparison.Ordinal);
        _ = ExtractStyle(styles, "Button.railAction:pointerover /template/ ContentPresenter#PART_ContentPresenter");
        _ = ExtractStyle(styles, "Button.railAction:pressed /template/ ContentPresenter#PART_ContentPresenter");
        Assert.Equal(1, actions.Split("Classes=\"railAction primaryRailAction buildRailAction\"", StringSplitOptions.None).Length - 1);
        // Build and the output shortcut are shared; each page keeps its inspection disclosure.
        Assert.Equal(2, actions.Split("Classes.reducedMotion=\"{Binding IsReducedMotionEnabled}\"", StringSplitOptions.None).Length - 1);
        Assert.Equal(2, shell.Split("Classes.reducedMotion=\"{Binding IsReducedMotionEnabled}\"", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("BuildActionTip", shell + actions, StringComparison.Ordinal);
        Assert.DoesNotContain("BuildActionTip", replaceSelection, StringComparison.Ordinal);
        Assert.DoesNotContain("ToolTip.Tip=\"{Binding Text.BuildActionLabel}\"", shell + actions, StringComparison.Ordinal);
        Assert.DoesNotContain("RenderTransform", railAction + railPresenter + primaryAction + actionLabel, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"{Binding Text.LatestOutputActionLabel}\"", actions, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.HelpText=\"{Binding Text.LatestOutputOpenFolderLabel}\"", actions, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Text.LatestOutputActionLabel}\"", actions, StringComparison.Ordinal);
        Assert.Contains("Pick(\"View file\", \"檢視檔案\")", ReadPresentationFile("ViewModels/ShellTextResources.Localized.cs"), StringComparison.Ordinal);
    }

    /// <summary>Every Merge mode and Replace host the one shared floating Build actions.</summary>
    [Fact]
    public void MergeAndReplaceShareTheFloatingBuildActions()
    {
        XDocument shell = XDocument.Parse(ReadPresentationFile("MainWindow.axaml"));
        XDocument workspace = XDocument.Parse(ReadPresentationFile("Views/MergeWorkspace.axaml"));
        XDocument actions = XDocument.Parse(ReadPresentationFile("Views/BuildActions.axaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement rail = Assert.Single(
            shell.Descendants(),
            element => (string?)element.Attribute(x + "Name") == "CompositionBuildActionRail");

        Assert.Equal("3", (string?)rail.Attribute("Grid.Row"));
        Assert.Null(rail.Attribute("Grid.RowSpan"));
        Assert.Equal("StackPanel", rail.Name.LocalName);
        Assert.Null(rail.Attribute("ZIndex"));
        Assert.Equal("Right", (string?)rail.Attribute("HorizontalAlignment"));
        Assert.Equal("Bottom", (string?)rail.Attribute("VerticalAlignment"));
        Assert.Equal("0,0,24,16", (string?)rail.Attribute("Margin"));
        Assert.Equal("Vertical", (string?)rail.Attribute("Orientation"));
        Assert.Equal("{DynamicResource NfcSpace8}", (string?)rail.Attribute("Spacing"));
        Assert.Equal("{Binding IsCompositionActionRailVisible}", (string?)rail.Attribute("IsHitTestVisible"));

        XElement replaceActions = Assert.Single(rail.Descendants(), element => (string?)element.Attribute(x + "Name") == "ReplaceBuildActions");
        Assert.Equal("BuildReplaceButton_OnClick", (string?)replaceActions.Attribute("BuildRequested"));
        Assert.Equal("{Binding Replace.CanBuildReplace}", (string?)replaceActions.Attribute("CanBuild"));
        XElement mergeActions = Assert.Single(rail.Descendants(), element => (string?)element.Attribute(x + "Name") == "MergeBuildActions");
        Assert.Equal("BuildMergeButton_OnClick", (string?)mergeActions.Attribute("BuildRequested"));
        Assert.Equal("{Binding Merge.CanBuildMerge}", (string?)mergeActions.Attribute("CanBuild"));
        XElement merge = Assert.Single(shell.Descendants(), element => element.Name.LocalName == "MergeWorkspace");
        Assert.Null(merge.Attribute("BuildRequested"));
        Assert.DoesNotContain(workspace.Descendants(), element => element.Name.LocalName is "Button" &&
            (string?)element.Attribute(x + "Name") == "MergeBuildButton");
        // No page keeps its own copy of the actions.
        Assert.DoesNotContain(
            shell.Descendants().Concat(workspace.Descendants()),
            element => ((string?)element.Attribute("Classes"))?.Contains("buildRailAction", StringComparison.Ordinal) == true
                || ((string?)element.Attribute("Classes"))?.Contains("outputRailAction", StringComparison.Ordinal) == true);

        XElement folder = Assert.Single(
            actions.Descendants(),
            element => (string?)element.Attribute("Command") == "{Binding BuildResult.RevealOutputCommand}");
        Assert.Equal("railAction outputRailAction", (string?)folder.Attribute("Classes"));
        Assert.NotNull(folder.Attribute("AutomationProperties.Name"));
        Assert.NotNull(folder.Attribute("AutomationProperties.HelpText"));
        Assert.Null(folder.Attribute("ToolTip.Tip"));
        _ = AssertRailContentUsesFixedIconSlot(folder);

        XElement build = Assert.Single(
            actions.Descendants(),
            element => (string?)element.Attribute("Click") == "BuildButton_OnClick");
        Assert.Equal("railAction primaryRailAction buildRailAction", (string?)build.Attribute("Classes"));
        Assert.Equal("{Binding CanBuild, ElementName=Root}", (string?)build.Attribute("IsEnabled"));
        Assert.NotNull(build.Attribute("AutomationProperties.HelpText"));
        Assert.Null(build.Attribute("ToolTip.Tip"));
        XElement icon = AssertRailContentUsesFixedIconSlot(build);
        Assert.Equal("M4 8.5H11V5L16 10L11 15V11.5H4Z", (string?)icon.Attribute("Data"));
    }

    private static XElement AssertRailContentUsesFixedIconSlot(XElement button)
    {
        XElement content = Assert.Single(button.Elements());
        Assert.Equal("Grid", content.Name.LocalName);
        Assert.Equal("*,44", (string?)content.Attribute("ColumnDefinitions"));
        XElement label = Assert.Single(content.Elements(), element => element.Name.LocalName == "TextBlock");
        Assert.Equal("0", (string?)label.Attribute("Grid.Column"));
        Assert.Equal("railActionLabel", (string?)label.Attribute("Classes"));
        XElement iconSlot = Assert.Single(content.Elements(), element => element.Name.LocalName == "Border");
        Assert.Equal("1", (string?)iconSlot.Attribute("Grid.Column"));
        Assert.Equal("railActionIconSlot", (string?)iconSlot.Attribute("Classes"));
        XElement icon = Assert.Single(iconSlot.Elements(), element => element.Name.LocalName == "Path");
        Assert.Equal("18", (string?)icon.Attribute("Width"));
        Assert.Equal("18", (string?)icon.Attribute("Height"));
        Assert.Equal("railActionIcon", (string?)icon.Attribute("Classes"));
        return icon;
    }
}
