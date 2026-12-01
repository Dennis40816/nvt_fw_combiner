namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>A committed Build exposes its outputs in both page-owned action columns.</summary>
    [Fact]
    public void SuccessfulBuildUsesActionableInlineNotice()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string workspace = ReadPresentationFile("Views/MergeWorkspace.axaml");
        string notice = ReadPresentationFile("Views/BuildCompletedNotice.axaml");

        Assert.Contains("<views:BuildCompletedNotice", shell, StringComparison.Ordinal);
        Assert.Contains("<views:BuildCompletedNotice", workspace, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding BuildResult.IsOpen}\"", notice, StringComparison.Ordinal);
        Assert.Contains("Content=\"{Binding BuildResult.OutputDisplayName}\"", notice, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding BuildResult.RevealOutputCommand}\"", notice, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding BuildResult.CloseCommand}\"", notice, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"RevealOutputFileButton_OnClick\"", notice, StringComparison.Ordinal);
    }

    /// <summary>AB A-only selection belongs to the one shared Build Settings surface.</summary>
    [Fact]
    public void AbBuildUsesSharedModeAwareBuildSettings()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string buildCodeBehind = ReadPresentationFile("MainWindow.Build.cs");
        string buildSettings = ReadPresentationFile("Views/OutputDeliveryConfirmationModal.axaml");
        string viewModel = ReadPresentationFile("ViewModels/OutputDeliveryConfirmationViewModel.cs");
        string notice = ReadPresentationFile("Views/BuildCompletedNotice.axaml");

        Assert.Contains("OutputDeliveryConfirmationModalHost", shell, StringComparison.Ordinal);
        Assert.Contains("RequestBuildOutputDeliveryAsync", buildCodeBehind, StringComparison.Ordinal);
        Assert.Contains("AdditionalDeliveryLabel", buildSettings, StringComparison.Ordinal);
        Assert.Contains("request.AdditionalDelivery?.DeliveryKind", viewModel, StringComparison.Ordinal);
        Assert.DoesNotMatch(
            "if \\(enabled\\)\\s*\\{\\s*AdditionalDeliveryEnabled = false",
            viewModel);
        Assert.DoesNotMatch(
            "if \\(AdditionalDeliveryEnabled\\)\\s*\\{\\s*BundleEnabled = false",
            viewModel);
        Assert.Contains("IsVisible=\"{Binding BuildResult.HasAdditionalOutput}\"", notice, StringComparison.Ordinal);
    }

    /// <summary>Replace retains its rail and Merge keeps output actions in the fixed workspace column.</summary>
    [Fact]
    public void CompositionBuildUsesPageOwnedFixedActions()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string shared = ReadPresentationFile("Resources/MainWindowSharedTemplates.axaml");
        string loading = ReadPresentationFile("Resources/MainWindowSharedTemplates.axaml");
        string buttonStyles = ReadPresentationFile("Styles/MainWindowButtonStyles.axaml");
        string shellStyles = ReadPresentationFile("Styles/MainWindowStyles.axaml");
        int latestOutputAction = shell.IndexOf("Command=\"{Binding RevealFileCommand}\"", StringComparison.Ordinal);
        string workspace = ReadPresentationFile("Views/MergeWorkspace.axaml");
        bool hasMergeBuildAction = workspace.Contains("Click=\"BuildButton_OnClick\"", StringComparison.Ordinal);
        int replaceBuildAction = shell.IndexOf("Click=\"BuildReplaceButton_OnClick\"", StringComparison.Ordinal);

        Assert.Contains("RowDefinitions=\"Auto,Auto,Auto,*,Auto\"", shell, StringComparison.Ordinal);
        Assert.Contains(
            "<ScrollViewer Grid.Row=\"3\" Classes=\"contentScrollSurface\" VerticalScrollBarVisibility=\"Visible\"",
            shell,
            StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CompositionBuildActionRail\"", shell, StringComparison.Ordinal);
        Assert.Contains("Grid.Row=\"3\"", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("ZIndex=\"1\"", shell, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment=\"Right\"", shell, StringComparison.Ordinal);
        Assert.Contains("VerticalAlignment=\"Bottom\"", shell, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding IsCompositionActionRailVisible}\"", shell, StringComparison.Ordinal);
        Assert.Contains("IsHitTestVisible=\"{Binding IsCompositionActionRailVisible}\"", shell, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding IsLatestOutputActionVisible}\"", shell, StringComparison.Ordinal);
        Assert.True(latestOutputAction >= 0);
        Assert.True(hasMergeBuildAction);
        Assert.True(replaceBuildAction > latestOutputAction);
        Assert.Contains("BuildRequested=\"BuildMergeButton_OnClick\"", shell, StringComparison.Ordinal);
        Assert.Contains("ColumnDefinitions=\"*,360\"", workspace, StringComparison.Ordinal);
        Assert.Contains("Orientation=\"Vertical\"", shell, StringComparison.Ordinal);
        Assert.Contains("ForegroundLoadingStatusTemplate", shell, StringComparison.Ordinal);
        Assert.Contains("Content=\"{Binding Merge.Inspection.Loading}\"", workspace, StringComparison.Ordinal);
        Assert.Contains("Content=\"{Binding Replace.Inspection.Loading}\"", shell, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding Merge.Inspection.Loading.IsExpanded}\"", workspace, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding Replace.Inspection.Loading.IsExpanded}\"", shell, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"ForegroundLoadingStatusTemplate\"", shared, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding ProgressPercentLabel}\"", loading, StringComparison.Ordinal);
        Assert.Contains("IsIndeterminate=\"{Binding ShouldAnimate}\"", loading, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding CancelCommand}\"", loading, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding RetryCommand}\"", loading, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", loading, StringComparison.Ordinal);
        Assert.Contains("Selector=\"Button.railAction\"", buttonStyles, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Button.floatingAction.build\"", buttonStyles, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Border.compositionActionRail\"", shellStyles, StringComparison.Ordinal);
        Assert.DoesNotContain("Classes=\"toolbarAction\"", shell, StringComparison.Ordinal);
    }

    /// <summary>CtrlRAM slots retain shared spacing while coverage uses the approved flat hierarchy.</summary>
    [Fact]
    public void CtrlRamGroupsUseExplicitVerticalSpacing()
    {
        string workflows = ReadPresentationFile("Resources/MainWindowWorkflowTemplates.axaml");
        string styles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml");
        string spaciousListStyle = ExtractStyle(styles, "ItemsControl.firmwareSlotGroups");

        Assert.Contains("ItemsSource=\"{Binding ReplaceSlotGroups}\"", workflows, StringComparison.Ordinal);
        Assert.Contains("Classes=\"spaciousList firmwareSlotGroups\"", workflows, StringComparison.Ordinal);
        Assert.DoesNotContain("ItemsSource=\"{Binding ReplaceCoverageGroups}\"", workflows, StringComparison.Ordinal);
        Assert.DoesNotContain("ItemsSource=\"{Binding ReplaceSelectedCoverageItems}\"", workflows, StringComparison.Ordinal);
        Assert.DoesNotContain("ItemsSource=\"{Binding ReplaceBaseCoverageItems}\"", workflows, StringComparison.Ordinal);
        Assert.DoesNotContain("Classes=\"memorySupportingRow\"", workflows, StringComparison.Ordinal);
        Assert.DoesNotContain("ItemsSource=\"{Binding CtrlRamOverview}\"", workflows, StringComparison.Ordinal);
        Assert.DoesNotContain("FocusPositions=\"{Binding CtrlRamPositions}\"", workflows, StringComparison.Ordinal);
        Assert.Contains(
            "<StackPanel Spacing=\"{DynamicResource NfcSpace12}\" />",
            spaciousListStyle,
            StringComparison.Ordinal);
    }

    /// <summary>Base and groups share a parent without an asymmetric Base-only padding wrapper.</summary>
    [Fact]
    public void CtrlRamBaseAndTopologyGroupsShareSpaciousPanelWidthBoundary()
    {
        var workflows = System.Xml.Linq.XDocument.Parse(
            ReadPresentationFile("Resources/MainWindowWorkflowTemplates.axaml"));
        System.Xml.Linq.XElement baseSlot = Assert.Single(
            workflows.Descendants(),
            element =>
                element.Name.LocalName == "ContentControl" &&
                (string?)element.Attribute("Content") == "{Binding ReplaceBaseSlot}" &&
                element.Parent?.Name.LocalName == "StackPanel");
        System.Xml.Linq.XElement section = Assert.IsType<System.Xml.Linq.XElement>(baseSlot.Parent);

        Assert.Contains(section.Elements(), element =>
            element.Name.LocalName == "ItemsControl" &&
            (string?)element.Attribute("ItemsSource") == "{Binding ReplaceSlotGroups}");
        Assert.Null(baseSlot.Attribute("Padding"));
        Assert.Equal("Stretch", (string?)baseSlot.Attribute("HorizontalAlignment"));
        Assert.Equal("Stretch", (string?)baseSlot.Attribute("HorizontalContentAlignment"));
    }
}
