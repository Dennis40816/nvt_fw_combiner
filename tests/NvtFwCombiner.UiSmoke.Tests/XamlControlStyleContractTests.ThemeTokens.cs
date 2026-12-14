using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Keeps shared shell visual tokens complete per theme and resolves every migrated resource reference.</summary>
    [Fact]
    public void SharedThemeTokensHaveUniqueDefinitionsAndOwnMigratedViews()
    {
        string application = ReadPresentationFile("App.axaml");
        string tokens = ReadPresentationFile("Styles/ThemeTokens.axaml");
        Match[] colorDefinitions = ReadThemeTokenDefinitions();
        Match[] shadowDefinitions = ReadThemeShadowTokenDefinitions();
        Match[] cornerRadiusDefinitions = ReadThemeCornerRadiusTokenDefinitions();
        Match[] spacingDefinitions = ReadThemeSpacingTokenDefinitions();
        Match[] fontSizeDefinitions = ReadThemeFontSizeTokenDefinitions();
        Match[] fontFamilyDefinitions = ReadThemeFontFamilyTokenDefinitions();
        var visualKeys = colorDefinitions
            .Concat(shadowDefinitions)
            .Select(static definition => definition.Groups["key"].Value)
            .ToHashSet(StringComparer.Ordinal);
        var definedKeys = colorDefinitions
            .Concat(shadowDefinitions)
            .Concat(cornerRadiusDefinitions)
            .Concat(spacingDefinitions)
            .Concat(fontSizeDefinitions)
            .Concat(fontFamilyDefinitions)
            .Select(static definition => definition.Groups["key"].Value)
            .ToHashSet(StringComparer.Ordinal);
        var themeDocument = XDocument.Parse(tokens);
        var presentation = (XNamespace)"https://github.com/avaloniaui";
        var x = (XNamespace)"http://schemas.microsoft.com/winfx/2006/xaml";
        var themeKeys = themeDocument
            .Root!
            .Element(presentation + "ResourceDictionary.ThemeDictionaries")!
            .Elements(presentation + "ResourceDictionary")
            .ToDictionary(
                dictionary => dictionary.Attribute(x + "Key")!.Value,
                dictionary => dictionary.Elements()
                    .Select(resource => resource.Attribute(x + "Key")!.Value)
                    .ToHashSet(StringComparer.Ordinal),
                StringComparer.Ordinal);

        Assert.Contains("<Application.Resources>", application, StringComparison.Ordinal);
        Assert.Contains(
            "<ResourceInclude Source=\"avares://NvtFwCombiner.Presentation.Avalonia/Styles/ThemeTokens.axaml\" />",
            application,
            StringComparison.Ordinal);
        Assert.NotEmpty(colorDefinitions);
        Assert.NotEmpty(shadowDefinitions);
        Assert.NotEmpty(cornerRadiusDefinitions);
        Assert.Equal(["Dark", "Light"], themeKeys.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(themeKeys["Light"].Order(StringComparer.Ordinal), themeKeys["Dark"].Order(StringComparer.Ordinal));
        Assert.Equal(visualKeys.Order(StringComparer.Ordinal), themeKeys["Light"].Order(StringComparer.Ordinal));
        Assert.All(
            colorDefinitions.GroupBy(static definition => definition.Groups["key"].Value, StringComparer.Ordinal),
            static definitions => Assert.Equal(2, definitions.Count()));
        Assert.All(
            shadowDefinitions.GroupBy(static definition => definition.Groups["key"].Value, StringComparer.Ordinal),
            static definitions => Assert.Equal(2, definitions.Count()));
        Assert.Equal(9, spacingDefinitions.Length);
        Assert.Equal(6, fontSizeDefinitions.Length);
        Assert.Equal(2, fontFamilyDefinitions.Length);
        Assert.Equal(colorDefinitions.Length, tokens.Split("<SolidColorBrush", StringSplitOptions.None).Length - 1);
        Assert.Equal(shadowDefinitions.Length, tokens.Split("<BoxShadows", StringSplitOptions.None).Length - 1);
        Assert.Equal(cornerRadiusDefinitions.Length, tokens.Split("<CornerRadius", StringSplitOptions.None).Length - 1);
        Assert.Equal(spacingDefinitions.Length + fontSizeDefinitions.Length, tokens.Split("<x:Double", StringSplitOptions.None).Length - 1);
        Assert.Equal(fontFamilyDefinitions.Length, tokens.Split("<FontFamily", StringSplitOptions.None).Length - 1);
        Assert.Equal(
            visualKeys.Count + cornerRadiusDefinitions.Length + spacingDefinitions.Length + fontSizeDefinitions.Length + fontFamilyDefinitions.Length,
            definedKeys.Count);
        Assert.Contains(
            fontFamilyDefinitions,
            static definition => StringComparer.Ordinal.Equals("NfcUiFontFamily", definition.Groups["key"].Value) &&
                                 StringComparer.Ordinal.Equals(
                                     "fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI",
                                     definition.Groups["value"].Value));
        Assert.Contains(
            fontFamilyDefinitions,
            static definition => StringComparer.Ordinal.Equals("NfcTechnicalFontFamily", definition.Groups["key"].Value) &&
                                 StringComparer.Ordinal.Equals("Cascadia Mono, Consolas", definition.Groups["value"].Value));
        foreach ((string key, string value) in new[]
                 {
                     ("NfcSpace2", "2"),
                     ("NfcSpace4", "4"),
                     ("NfcSpace8", "8"),
                     ("NfcSpace12", "12"),
                     ("NfcSpace16", "16"),
                     ("NfcSpace24", "24"),
                 })
        {
            Assert.Contains(
                spacingDefinitions,
                definition => StringComparer.Ordinal.Equals(key, definition.Groups["key"].Value) &&
                              StringComparer.Ordinal.Equals(value, definition.Groups["value"].Value));
        }
        foreach ((string key, string value) in new[]
                 {
                     ("NfcFontSize10", "10"),
                     ("NfcFontSize11", "11"),
                     ("NfcFontSize12", "12"),
                     ("NfcFontSize13", "13"),
                     ("NfcFontSize14", "14"),
                     ("NfcFontSize16", "16"),
                 })
        {
            Assert.Contains(
                fontSizeDefinitions,
                definition => StringComparer.Ordinal.Equals(key, definition.Groups["key"].Value) &&
                              StringComparer.Ordinal.Equals(value, definition.Groups["value"].Value));
        }

        string[] migratedPaths =
        [
            "MainWindow.axaml",
            "Styles/MainWindowControlStyles.axaml",
            "Styles/MemoryCoverageStyles.axaml",
            "Styles/OutputLayoutPanelStyles.axaml",
            "Styles/OutputLayoutPartsStyles.axaml",
            "Views/OutputLayoutPanel.axaml",
            "Styles/MainWindowStyles.axaml",
            "Styles/MainWindowButtonStyles.axaml",
            "Styles/MainWindowVisualStyles.axaml",
            "Views/OutputDeliveryConfirmationModal.axaml",
            "Views/ToastCard.axaml",
            "Views/ForegroundLoadingSurface.axaml",
            "Views/HexEditorInsertBytesModal.axaml",
            "Views/HexEditorSaveModal.axaml",
            "Views/ReplaceSelectionModal.axaml",
            "Views/WorkflowContextSetupModal.axaml",
            "Resources/MainWindowPageTemplates.axaml",
            "Resources/MainWindowReportAuditTemplates.axaml",
            "Resources/MainWindowReportChangeTemplates.axaml",
            "Resources/MainWindowReportHistoryTemplates.axaml",
            "Resources/MainWindowReportInputTemplates.axaml",
            "Resources/MainWindowReportOperationTemplates.axaml",
            "Resources/MainWindowReportPanels.axaml",
            "Resources/MainWindowReportTemplates.axaml",
            "Resources/MainWindowSharedTemplates.axaml",
            "Resources/MainWindowWorkflowTemplates.axaml",
            "Resources/MainWindowShellPanels.axaml",
            "Views/FirmwareSlotCard.axaml",
            "Views/HexEditorPanel.axaml",
            "Views/ReportCodeBlockView.axaml",
            "Views/ReportModal.axaml",
        ];

        foreach (string path in migratedPaths)
        {
            string content = ReadPresentationFile(path);
            Match[] references = [.. DynamicThemeReferencePattern.Matches(content).Cast<Match>()];
            string[] colorLiterals = [.. ColorLiteralPattern.Matches(content).Select(static literal => literal.Value)];

            Assert.NotEmpty(references);
            Assert.Empty(references
                .Select(static reference => reference.Groups["key"].Value)
                .Except(definedKeys, StringComparer.Ordinal));
            Assert.Empty(colorLiterals);
        }

        Assert.All(
            ReadPresentationXamlFiles().Where(content => !StringComparer.Ordinal.Equals(content, tokens)),
            static content =>
            {
                Assert.DoesNotContain("fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI", content, StringComparison.Ordinal);
                Assert.DoesNotContain("Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC", content, StringComparison.Ordinal);
                Assert.DoesNotContain("Cascadia Mono, Consolas", content, StringComparison.Ordinal);
            });

        var referencedKeys = ReadPresentationXamlFiles()
            .SelectMany(content => DynamicThemeReferencePattern.Matches(content)
                .Cast<Match>()
                .Select(static reference => reference.Groups["key"].Value))
            .ToHashSet(StringComparer.Ordinal);

        // Generated panel and parts visuals resolve shared resources in C#.
        foreach (string consumer in new[]
        {
            "Views/HexViewportControl.Theme.cs",
            "Views/OutputLayoutVisuals.cs",
            "Views/OutputLayoutPanelPresenter.cs",
            "Views/OutputLayoutDetails.cs",
            "Views/CtrlRamZoomBar.cs",
            "Views/OutputLayoutBankSwitch.cs",
            "Views/SharedInputHintRow.cs",
        })
        {
            referencedKeys.UnionWith(PresentationThemeResourceRegex().Matches(ReadPresentationFile(consumer))
                .Select(static reference => reference.Groups["key"].Value));
        }
        // The zoom display forms fill keys dynamically for every typed fill role.
        Assert.Contains("$\"NfcMemory{part.FillRole}FillBrush\"",
            ReadPresentationFile("ViewModels/CtrlRamZoomDisplay.cs"), StringComparison.Ordinal);
        foreach (MemoryCoverageFillRole role in Enum.GetValues<MemoryCoverageFillRole>())
        {
            string key = $"NfcMemory{role}FillBrush";
            Assert.Contains(key, themeKeys["Light"]);
            Assert.Contains(key, themeKeys["Dark"]);
            _ = referencedKeys.Add(key);
        }
        Assert.Empty(referencedKeys.Except(definedKeys, StringComparer.Ordinal));
        Assert.Empty(definedKeys.Except(referencedKeys, StringComparer.Ordinal));
    }

    /// <summary>Prevents the common layout scale from drifting into repeated raw XAML literals.</summary>
    [Fact]
    public void CommonLayoutSpacingAndTypographyUseSharedScaleTokens()
    {
        Assert.All(
            ReadPresentationXamlFiles().Where(content => !StringComparer.Ordinal.Equals(
                content,
                ReadPresentationFile("Styles/ThemeTokens.axaml"))),
            static content => Assert.False(
                RawCommonSpacingPattern.IsMatch(content),
                "Common spacing literals must use the shared NfcSpace tokens."));
        Assert.All(
            ReadPresentationXamlFiles().Where(content => !StringComparer.Ordinal.Equals(
                content,
                ReadPresentationFile("Styles/ThemeTokens.axaml"))),
            static content => Assert.False(
                RawCommonFontSizePattern.IsMatch(content),
                "Common font-size literals must use the shared NfcFontSize tokens."));
    }

    /// <summary>Shares workflow spacing by role without changing approved values or unrelated spacing.</summary>
    [AvaloniaFact]
    public void WorkflowSpacingRolesPreserveApprovedGeometry()
    {
        Match[] spacingDefinitions = ReadThemeSpacingTokenDefinitions();
        foreach ((string key, string value) in new[]
                 {
                     ("NfcFieldSpacing", "3"),
                     ("NfcWorkflowGroupSpacing", "14"),
                     ("NfcWorkspaceColumnSpacing", "18"),
                 })
        {
            Match definition = Assert.Single(spacingDefinitions, definition =>
                StringComparer.Ordinal.Equals(key, definition.Groups["key"].Value));
            Assert.Equal(value, definition.Groups["value"].Value);
        }

        foreach ((string path, int fields, int groups, int columns) in new[]
                 {
                     ("MainWindow.axaml", 1, 0, 1),
                     ("Views/MergeWorkspace.axaml", 0, 0, 1),
                     ("Views/WorkflowPageHeader.axaml", 1, 0, 0),
                     ("Views/GeneralMergeSources.axaml", 1, 0, 0),
                     ("Resources/MainWindowWorkflowTemplates.axaml", 5, 4, 0),
                     ("Resources/MainWindowSharedTemplates.axaml", 0, 0, 0),
                 })
        {
            var document = XDocument.Parse(ReadPresentationFile(path));
            XElement[] fieldCallers = [.. document.Descendants().Where(element =>
                (string?)element.Attribute("Spacing") == "{DynamicResource NfcFieldSpacing}")];
            Assert.Equal(fields, fieldCallers.Length);
            Assert.All(fieldCallers, static element =>
            {
                Assert.Equal("StackPanel", element.Name.LocalName);
                Assert.Contains(element.Elements(), static child =>
                    child.Name.LocalName == "TextBlock" &&
                    (HasClass(child, "fieldLabel") || HasClass(child, "sectionTitle")));
            });
            XAttribute[] groupCallers = [.. document.Descendants().Attributes().Where(attribute =>
                attribute.Value == "{DynamicResource NfcWorkflowGroupSpacing}")];
            Assert.Equal(groups, groupCallers.Length);
            Assert.All(groupCallers, static attribute => Assert.Equal(
                attribute.Parent!.Name.LocalName == "Grid" ? "ColumnSpacing" : "Spacing",
                attribute.Name.LocalName));
            XElement[] workspaceCallers = [.. document.Descendants().Where(element =>
                (string?)element.Attribute("ColumnSpacing") == "{DynamicResource NfcWorkspaceColumnSpacing}")];
            Assert.Equal(columns, workspaceCallers.Length);
            Assert.All(workspaceCallers, element =>
            {
                Assert.Equal("Grid", element.Name.LocalName);
                Assert.Equal("1.15*,430",
                    (string?)element.Attribute("ColumnDefinitions"));
            });
        }

        var workflow = XDocument.Parse(ReadPresentationFile("Resources/MainWindowWorkflowTemplates.axaml"));
        Assert.DoesNotContain(workflow.Descendants(), static element =>
            element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" &&
                attribute.Value == "ReplaceCoverageStateLegend"));

        MemoryCoverageSegmentViewModel segment = new(
            "range", "DP BIN", "Summary sentence.", MemoryCoverageFillRole.Dp, 100,
            disposition: MemoryWorkflowDisposition.WillWrite,
            rangeStart: 0,
            rangeEndExclusive: 100,
            addressSpaceId: "flash",
            preservationDetails:
            [
                new MemoryLayoutPreservationDetail("kept", 0, MemoryEndpointIdentity.NotApplicable,
                    "reference-base", new ByteRange(0, 4), new ByteRange(4, 4)),
            ]);
        OutputLayoutPanelModel model = new([segment]);
        using OutputLayoutPanelTestHost host = new(model);
        host.Click(host.Row("1"));
        host.Click(host.Technical("1"));
        Control details = OutputLayoutPanelTestHost.Body(host.Technical("1"));
        DiffDlmPreservationDetailViewModel preservation = Assert.Single(segment.PreservationDetails);
        StackPanel preservationDetails = Assert.Single(details.GetVisualDescendants().OfType<StackPanel>(),
            panel => panel.Children.OfType<TextBlock>().Any(text => text.Text == preservation.ArtifactRangeLabel));
        Assert.True(preservationDetails.IsEffectivelyVisible);
        Assert.Equal(
            [preservation.IcLabel, preservation.BlockLabel, preservation.ArtifactRangeLabel,
                preservation.FlashRangeLabel, preservation.DispositionLabel],
            preservationDetails.Children.OfType<TextBlock>().Select(static text => text.Text));
        // The old card used 3; the output layout panel replaces it and uses the NfcSpace2 token.
        Assert.Equal(2, preservationDetails.Spacing);
    }

    /// <summary>Keeps the three Home preview headings on their shared semantic visual role.</summary>
    [Fact]
    public void HomePreviewTitlesUseSharedPreviewTitleRole()
    {
        string styles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml");
        string pages = ReadPresentationFile("Resources/MainWindowPageTemplates.axaml");

        Assert.Contains("Selector=\"TextBlock.previewTitle\"", styles, StringComparison.Ordinal);
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"24\" />", ExtractStyle(styles, "TextBlock.previewTitle"), StringComparison.Ordinal);
        Assert.DoesNotContain("FontSize=\"25\"", pages, StringComparison.Ordinal);
    }

    /// <summary>Both live workflow headers follow the window language and keep their titles aligned.</summary>
    [AvaloniaFact]
    public async Task HomePageWorkflowHeadersFollowLanguageChangesInMainWindow()
    {
        using var workspace = TempWorkspace.Create("home-headers");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.ShowHomeCommand.Execute(null);
        ContentControl home = host.Window.FindControl<ContentControl>("HomePageHost")!;
        TextBlock[] Headings(string role)
        {
            return [.. home.GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.IsEffectivelyVisible && text.DataContext is PlanningCardText && text.Classes.Contains(role))
                .OrderBy(text => host.Bounds(text).X)];
        }

        foreach (bool chinese in new[] { false, true })
        {
            host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            host.Render();
            TextBlock[] kickers = Headings("workflowKicker");
            TextBlock[] titles = Headings("previewTitle");
            string kicker = chinese ? "流程" : "WORKFLOW";
            Assert.Equal([kicker, kicker], kickers.Select(text => text.Text));
            Assert.Equal([chinese ? "取代" : "Replace", chinese ? "合併" : "Merge"], titles.Select(text => text.Text));
            Assert.Equal([chinese ? "選擇取代流程。" : "Choose a replacement workflow.",
                chinese ? "Standard、AB Code 與自訂流程。" : "Standard, AB Code, and Customized workflows."],
                Headings("pageSubtitle").Select(text => text.Text));
            Assert.True(host.Bounds(titles[0]).Right < host.Bounds(titles[1]).Left);
            Assert.Equal(host.Bounds(titles[0]).Y, host.Bounds(titles[1]).Y);
            Assert.All(kickers.Concat(titles), text => Assert.False(Assert.Single(text.TextLayout.TextLines).HasCollapsed));
        }
    }

    /// <summary>Home typography uses named roles while preserving the approved geometry.</summary>
    [Fact]
    public void HomeTypographyUsesSharedSemanticRolesWithoutLocalOverrides()
    {
        var pages = XDocument.Parse(ReadPresentationFile("Resources/MainWindowPageTemplates.axaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement home = Assert.Single(pages.Descendants(), element =>
            element.Name.LocalName == "DataTemplate" &&
            (string?)element.Attribute(x + "Key") == "HomePageTemplate");
        XElement card = Assert.Single(pages.Descendants(), element =>
            element.Name.LocalName == "DataTemplate" &&
            (string?)element.Attribute(x + "Key") == "WorkflowEntryCardTemplate");
        XElement header = Assert.Single(pages.Descendants(), element =>
            (string?)element.Attribute(x + "Key") == "WorkflowPreviewHeaderTemplate");
        XElement[] hosts = [.. home.Descendants().Where(element =>
            (string?)element.Attribute("ContentTemplate") == "{StaticResource WorkflowPreviewHeaderTemplate}")];
        Assert.Equal(["{Binding Replace.ReplacePreview}", "{Binding Merge.MergePreview}"],
            hosts.Select(host => (string?)host.Attribute("Content")));
        foreach (XElement host in hosts)
        {
            host.ReplaceWith(header.Elements());
        }
        XElement[] textBlocks = [.. home.Descendants().Concat(card.Descendants())
            .Where(element => element.Name.LocalName == "TextBlock")];

        Assert.Equal(3, textBlocks.Count(element => HasClass(element, "previewTitle")));
        Assert.Equal(3, textBlocks.Count(element => HasClass(element, "workflowKicker")));
        Assert.Equal(3, textBlocks.Count(element => HasClass(element, "pageSubtitle")));
        _ = Assert.Single(textBlocks, element => HasClass(element, "workflowActionText"));
        Assert.Equal(5, home.Descendants().Count(element =>
            (string?)element.Attribute("ContentTemplate") == "{StaticResource WorkflowEntryCardTemplate}"));
        Assert.All(textBlocks, static textBlock =>
        {
            Assert.Null(textBlock.Attribute("FontFamily"));
            Assert.Null(textBlock.Attribute("FontSize"));
            Assert.Null(textBlock.Attribute("FontWeight"));
            Assert.Null(textBlock.Attribute("Foreground"));
        });
    }

    /// <summary>Only dynamic workflow readiness remains visible; Standard keeps slot-owned status and drop behavior.</summary>
    [Fact]
    public void StandardMergeOmitsDuplicatedReadinessStripWhileDynamicModesRetainIt()
    {
        var templates = XDocument.Parse(ReadPresentationFile("Resources/MainWindowWorkflowTemplates.axaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement mergeTemplate = Assert.Single(templates.Descendants(), element =>
            element.Name.LocalName == "DataTemplate" &&
            (string?)element.Attribute(x + "Key") == "MergeModeContentTemplate");

        XElement slots = Assert.Single(mergeTemplate.Descendants(), element =>
            (string?)element.Attribute("ItemsSource") == "{Binding MergeSlots}");
        Assert.Equal("{StaticResource FirmwareSlotCardTemplate}", (string?)slots.Attribute("ItemTemplate"));
        XElement shared = slots.Parent!;
        XElement modes = Assert.Single(shared.Parent!.Descendants(), element => element.Name.LocalName == "MultiBinding");
        Assert.Equal("{x:Static converters:BoolConverters.Or}", (string?)modes.Attribute("Converter"));
        Assert.Equal(["IsNormalMergeModeSelected", "IsAbCodeMergeModeSelected"],
            modes.Elements().Select(binding => (string?)binding.Attribute("Path")));
        _ = Assert.Single(shared.Elements(), element =>
            (string?)element.Attribute("IsVisible") == "{Binding IsNormalMergeModeSelected}");
        _ = Assert.Single(shared.Elements(), element =>
            (string?)element.Attribute("IsVisible") == "{Binding IsAbCodeMergeModeSelected}" &&
            element.Name.LocalName == "StackPanel");
        XElement abReadiness = Assert.Single(shared.Descendants(), IsMergeReadinessProjection);
        Assert.Equal("{Binding IsAbCodeMergeModeSelected}", (string?)abReadiness.Parent!.Attribute("IsVisible"));
        XElement general = Assert.Single(mergeTemplate.Descendants(), element =>
            (string?)element.Attribute("IsVisible") == "{Binding IsGeneralMergeModeSelected}");
        XElement readiness = Assert.Single(general.Descendants(), IsMergeReadinessProjection);
        Assert.Equal("{Binding !CanBuildMerge}", (string?)readiness.Parent!.Attribute("IsVisible"));
        Assert.Contains(
            "DragDrop.AllowDrop=\"{Binding Display.CanSelectFile, ElementName=Root}\"",
            ReadPresentationFile("Views/FirmwareSlotCard.axaml"),
            StringComparison.Ordinal);
        AssertHostsSharedBlocker("MainWindow.axaml", "Merge");
    }

    /// <summary>Replace output avoids a repeated status row while Build owns an accessible blocker.</summary>
    [Fact]
    public void ReplaceOutputOmitsDuplicatedReadinessStripAndBuildOwnsAccessibleBlocker()
    {
        string workflowSource = ReadPresentationFile("Resources/MainWindowWorkflowTemplates.axaml");
        var templates = XDocument.Parse(workflowSource);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement replaceOutput = XDocument.Parse(ReadPresentationFile("Views/OutputLayoutPanel.axaml")).Root!;
        XElement replaceMode = Assert.Single(templates.Descendants(), element =>
            element.Name.LocalName == "DataTemplate" &&
            (string?)element.Attribute(x + "Key") == "ReplaceModeContentTemplate");

        Assert.DoesNotContain(replaceOutput.Descendants(), IsReplaceReadinessProjection);
        Assert.DoesNotContain(replaceMode.Descendants(), IsReplaceReadinessProjection);
        XElement replaceBuild = Assert.Single(XDocument.Parse(ReadPresentationFile("MainWindow.axaml")).Descendants(),
            element => element.Name.LocalName == "BuildActions" &&
                (string?)element.Attribute(x + "Name") == "ReplaceBuildActions");
        Assert.Equal("{Binding Replace.ReplaceReadinessStatus}", (string?)replaceBuild.Attribute("ReadinessStatus"));

        AssertHostsSharedBlocker("MainWindow.axaml", "Replace");
    }

    private static void AssertHostsSharedBlocker(string hostFile, string page)
    {
        XElement host = Assert.Single(XDocument.Parse(ReadPresentationFile(hostFile)).Descendants(),
            element => element.Name.LocalName == "BuildActions" &&
                (string?)element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")) == page + "BuildActions");
        Assert.Equal($"{{Binding Has{page}BuildBlocker}}", (string?)host.Attribute("HasBlocker"));
        Assert.Equal($"{{Binding {page}BuildBlockerText}}", (string?)host.Attribute("BlockerText"));
        Assert.Equal($"{{Binding {page}BuildBlockerCard}}", (string?)host.Attribute("BlockerCard"));

        XElement blocker = Assert.Single(XDocument.Parse(ReadPresentationFile("Views/BuildActions.axaml")).Descendants(),
            element => element.Name.LocalName == "Border" &&
                (string?)element.Attribute("IsVisible") == "{Binding HasBlocker, ElementName=Root}");
        Assert.All(["AutomationProperties.HelpText", "AutomationProperties.Name"], name => Assert.Equal(
            "{Binding BlockerText, ElementName=Root}",
            blocker.Attributes().Single(attribute => attribute.Name.LocalName == name).Value));
        _ = Assert.Single(blocker.Descendants(), element => element.Name.LocalName == "IssueDetailsCard");
        Assert.Equal(
            "True",
            blocker.Attributes().Single(attribute =>
                attribute.Name.LocalName == "FocusToolTipBehavior.IsEnabled").Value);
    }

    [GeneratedRegex("\"(?<key>Nfc[A-Za-z0-9]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex PresentationThemeResourceRegex();

    private static bool IsMergeReadinessProjection(XElement element)
    {
        return element.Name.LocalName == "TextBlock" &&
            (string?)element.Attribute("Text") == "{Binding MergeReadinessStatus}";
    }

    private static bool IsReplaceReadinessProjection(XElement element)
    {
        return element.Name.LocalName == "TextBlock" &&
            (string?)element.Attribute("Text") == "{Binding ReplaceReadinessStatus}";
    }
}
