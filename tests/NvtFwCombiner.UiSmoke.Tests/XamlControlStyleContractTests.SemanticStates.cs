using System.Xml.Linq;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Keeps typed firmware fact state in the ViewModel while shared styles own each presentation.</summary>
    [Fact]
    public void FirmwareSlotFactsUseSharedNormalAndWarningVisualStates()
    {
        string styles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml") +
            ReadPresentationFile("Styles/FirmwareSlotExperienceStyles.axaml");
        string factTemplate = ExtractDataTemplate(
            ReadPresentationFile("Resources/MainWindowSharedTemplates.axaml"),
            "FirmwareSlotInformationFactTemplate");
        string viewModel = ReadPresentationFile("ViewModels/FirmwareSlotFactViewModel.cs");
        string pendingStyle = ExtractStyle(styles, "Border.firmwareSlotFact.pendingInput");
        string warningStyle = ExtractStyle(styles, "Border.firmwareSlotFact.warning");
        string errorStyle = ExtractStyle(styles, "Border.firmwareSlotFact.error");
        string warningTextStyle = ExtractStyle(styles, "Border.firmwareSlotFact.warning TextBlock");
        string valueStyle = ExtractStyle(styles, "TextBlock.firmwareSlotFactValue");

        Assert.Contains("Value=\"{DynamicResource NfcWarningSurfaceBrush}\"", warningStyle, StringComparison.Ordinal);
        Assert.Contains("Value=\"{DynamicResource NfcWarningBorderStrongBrush}\"", warningStyle, StringComparison.Ordinal);
        Assert.Contains("NfcAccentSurfaceBrush", pendingStyle, StringComparison.Ordinal);
        Assert.DoesNotContain("<Style Selector=\"Border.firmwareSlotFact.unknown\">", styles, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "<Style Selector=\"Border.firmwareSlotFact\">",
            ReadPresentationFile("Styles/MainWindowControlStyles.axaml"),
            StringComparison.Ordinal);
        Assert.Contains("NfcCriticalSurfaceBrush", errorStyle, StringComparison.Ordinal);
        Assert.Contains("Selector=\"TextBlock.firmwareSlotFactLabel\"", styles, StringComparison.Ordinal);
        Assert.Contains("Selector=\"TextBlock.firmwareSlotFactValue\"", styles, StringComparison.Ordinal);
        Assert.Contains("Value=\"{DynamicResource NfcWarningTextBrush}\"", warningTextStyle, StringComparison.Ordinal);

        Assert.Contains("Classes=\"firmwareSlotFact\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Classes.error=\"{Binding IsError}\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Classes.pendingInput=\"{Binding IsPendingInput}\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Classes.unknown=\"{Binding IsUnknown}\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Classes.warning=\"{Binding IsWarning}\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Classes=\"firmwareSlotFactLabel\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Classes=\"firmwareSlotFactValue\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Value=\"{DynamicResource NfcTechnicalFontFamily}\"", valueStyle, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Label}\"", factTemplate, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Value}\"", factTemplate, StringComparison.Ordinal);
        Assert.DoesNotContain("BackgroundBrush", factTemplate, StringComparison.Ordinal);
        Assert.DoesNotContain("LabelForegroundBrush", factTemplate, StringComparison.Ordinal);

        Assert.DoesNotContain("Avalonia.Media", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Brush.Parse", viewModel, StringComparison.Ordinal);
        Assert.Contains("FirmwareSlotFactState State", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("bool IsWarning = false", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Legacy", factTemplate, StringComparison.Ordinal);
    }

    /// <summary>Keeps empty requirements distinct while one semantic state surface owns selected-file meaning.</summary>
    [Fact]
    public void FirmwareSlotCompletionUsesOrderedSharedVisualStates()
    {
        string tokens = ReadPresentationFile("Styles/ThemeTokens.axaml");
        string styles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml") +
            ReadPresentationFile("Styles/FirmwareSlotExperienceStyles.axaml");
        string slotCard = ReadPresentationFile("Views/FirmwareSlotCard.axaml");
        string viewModel = ReadPresentationFile("ViewModels/FirmwareSlotViewModel.cs");
        string missingSlot = ExtractStyle(styles, "Border.fileDropZone.firmwareSlot");
        string optionalSlot = ExtractStyle(styles, "Border.fileDropZone.firmwareSlot.optional");
        string selectedSlot = ExtractStyle(styles, "Border.fileDropZone.firmwareSlot.hasFile");
        string compactSlot = ExtractStyle(styles, "Border.fileDropZone.firmwareSlot.compactExperience");
        string missingBadge = ExtractStyle(styles, "Label.slotBadge.firmwareSlotRequirement");
        string optionalBadge = ExtractStyle(styles, "Label.slotBadge.firmwareSlotRequirement.optional");
        string selectedBadge = ExtractStyle(styles, "Label.slotBadge.firmwareSlotRequirement.hasFile");

        Assert.Contains("x:Key=\"NfcRequiredMissingBorderBrush\" Color=\"#FCA5A5\"", tokens, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"NfcRequiredMissingBadgeSurfaceBrush\" Color=\"#FEE2E2\"", tokens, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"NfcRequiredSelectedBorderBrush\" Color=\"#86EFAC\"", tokens, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"NfcSuccessEmphasisBrush\" Color=\"#15803D\"", tokens, StringComparison.Ordinal);

        Assert.Contains("NfcCriticalSurfaceBrush", missingSlot, StringComparison.Ordinal);
        Assert.Contains("NfcRequiredMissingBorderBrush", missingSlot, StringComparison.Ordinal);
        Assert.Contains("Value=\"1.5\"", missingSlot, StringComparison.Ordinal);
        Assert.Contains("NfcSurfaceSubtleBrush", optionalSlot, StringComparison.Ordinal);
        Assert.Contains("NfcBorderBrush", optionalSlot, StringComparison.Ordinal);
        Assert.Contains("NfcSuccessSurfaceBrush", selectedSlot, StringComparison.Ordinal);
        Assert.Contains("NfcRequiredSelectedBorderBrush", selectedSlot, StringComparison.Ordinal);
        Assert.True(
            styles.IndexOf(selectedSlot, StringComparison.Ordinal) > styles.IndexOf(optionalSlot, StringComparison.Ordinal),
            "The retired full-card state remains earlier than the canonical compact override.");
        Assert.Contains("NfcSurfaceBrush", compactSlot, StringComparison.Ordinal);
        Assert.Contains("NfcBorderBrush", compactSlot, StringComparison.Ordinal);
        Assert.True(
            styles.IndexOf(compactSlot, StringComparison.Ordinal) > styles.IndexOf(selectedSlot, StringComparison.Ordinal),
            "The canonical card keeps semantic color on its compact indicator rather than the whole card.");

        Assert.Contains("NfcRequiredMissingBadgeSurfaceBrush", missingBadge, StringComparison.Ordinal);
        Assert.Contains("NfcDangerTextBrush", missingBadge, StringComparison.Ordinal);
        Assert.Contains("NfcAccentSurfaceBrush", optionalBadge, StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush", optionalBadge, StringComparison.Ordinal);
        Assert.Contains("NfcRequiredSelectedBadgeSurfaceBrush", selectedBadge, StringComparison.Ordinal);
        Assert.Contains("Classes=\"fileDropZone firmwareSlot compactExperience\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.hasFile=\"{Binding Display.HasFile, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.DoesNotContain("LegacySlotPresentation", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.checking=\"{Binding Display.IsSemanticStateChecking, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.error=\"{Binding Display.IsSemanticStateError, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.notApplicable=\"{Binding Display.IsSemanticStateNotApplicable, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.verified=\"{Binding Display.IsSemanticStateVerified, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.warning=\"{Binding Display.IsSemanticStateWarning, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Stretch=\"Uniform\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("<views:IssueDetailsCard DataContext=\"{Binding IssueCard}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes.optional=\"{Binding IsOptional}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes=\"compactBadge slotBadge firmwareSlotRequirement availableInput\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Content=\"{Binding RequirementLabel}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding Display.IsRequirementLabelVisible, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("firmwareSlotRequirement.hasFile", styles, StringComparison.Ordinal);
        Assert.DoesNotContain("SlotBackgroundBrush", slotCard, StringComparison.Ordinal);
        Assert.DoesNotContain("RequirementBadgeForegroundBrush", slotCard, StringComparison.Ordinal);
        Assert.DoesNotContain("SlotBackgroundBrush", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("RequirementBadgeForegroundBrush", viewModel, StringComparison.Ordinal);
    }

    /// <summary>Notifies every property bound by the slot's semantic classes as one selected input changes health.</summary>
    [Fact]
    public void FirmwareSlotInspectionStatesNotifyEveryBoundVisualClass()
    {
        var slot = new FirmwareSlotViewModel(
            "base",
            "Base firmware",
            "Complete firmware",
            FirmwareSlotKind.Base);
        var notifications = new HashSet<string>(StringComparer.Ordinal);
        slot.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
            {
                _ = notifications.Add(args.PropertyName);
            }
        };

        Assert.False(slot.HasFile);
        slot.FilePath = "C:\\firmware\\base.bin";
        Assert.True(slot.HasFile);
        Assert.True(slot.IsSemanticStateChecking);
        Assert.Contains(nameof(FirmwareSlotViewModel.HasFile), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsSemanticStateChecking), notifications);

        notifications.Clear();
        slot.SetInputInspectionPending("Inspecting");
        Assert.True(slot.IsInputInspectionPending);
        Assert.False(slot.IsInputInspectionValid);
        Assert.True(slot.IsSemanticStateChecking);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionPending), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionValid), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsSemanticStateChecking), notifications);

        notifications.Clear();
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Valid, "Ready");
        Assert.False(slot.IsInputInspectionPending);
        Assert.True(slot.IsInputInspectionValid);
        Assert.True(slot.IsSemanticStateVerified);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionPending), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionValid), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsSemanticStateVerified), notifications);

        notifications.Clear();
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Warning, "Review warning");
        Assert.False(slot.IsInputInspectionValid);
        Assert.True(slot.IsInputInspectionWarning);
        Assert.True(slot.IsSemanticStateWarning);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionValid), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionWarning), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsSemanticStateWarning), notifications);

        notifications.Clear();
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "Fix input");
        Assert.False(slot.IsInputInspectionWarning);
        Assert.True(slot.IsInputInspectionBlocking);
        Assert.True(slot.IsSemanticStateError);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionWarning), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsInputInspectionBlocking), notifications);
        Assert.Contains(nameof(FirmwareSlotViewModel.IsSemanticStateError), notifications);
    }

    /// <summary>Keeps each slot icon category visually distinct while geometry and accessible tooltips stay in the ViewModel.</summary>
    [Fact]
    public void FirmwareSlotIconsUseSharedCategoryVisualStates()
    {
        string tokens = ReadPresentationFile("Styles/ThemeTokens.axaml");
        string styles = ReadPresentationFile("Styles/MainWindowVisualStyles.axaml");
        string slotCard = ReadPresentationFile("Views/FirmwareSlotCard.axaml");
        string viewModel = ReadPresentationFile("ViewModels/FirmwareSlotViewModel.Icons.cs");

        foreach ((string key, string color) in new[]
                 {
                     ("NfcReferenceInputSurfaceBrush", "#EEF2FF"),
                     ("NfcReferenceInputBorderBrush", "#C7D2FE"),
                     ("NfcReferenceInputTextBrush", "#4338CA"),
                     ("NfcControllerInputSurfaceBrush", "#F5F3FF"),
                     ("NfcControllerInputBorderBrush", "#DDD6FE"),
                     ("NfcControllerInputTextBrush", "#6D28D9"),
                     ("NfcCautionBorderSoftBrush", "#FDE68A"),
                 })
        {
            Assert.Contains($"x:Key=\"{key}\" Color=\"{color}\"", tokens, StringComparison.Ordinal);
        }

        AssertIconStyle(styles, "bin", "NfcCautionSurfaceBrush", "NfcCautionBorderSoftBrush", "NfcCautionTextBrush");
        AssertIconStyle(styles, "base", "NfcReferenceInputSurfaceBrush", "NfcReferenceInputBorderBrush", "NfcReferenceInputTextBrush");
        AssertIconStyle(styles, "dp", "NfcAccentSurfaceSubtleBrush", "NfcAccentBorderLightBrush", "NfcAccentStrongBrush");
        AssertIconStyle(styles, "tp", "NfcSuccessSurfaceBrush", "NfcSuccessBorderBrush", "NfcSuccessEmphasisBrush");
        AssertIconStyle(styles, "ctrlRam", "NfcControllerInputSurfaceBrush", "NfcControllerInputBorderBrush", "NfcControllerInputTextBrush");

        Assert.Contains("xmlns:converters=\"clr-namespace:Avalonia.Data.Converters;assembly=Avalonia.Base\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Converter={x:Static converters:ObjectConverters.Equal}", slotCard, StringComparison.Ordinal);
        foreach (string kind in new[] { "Unknown", "Base", "Dp", "Tp", "CtrlRam" })
        {
            Assert.Contains($"ConverterParameter={{x:Static vm:FirmwareSlotKind.{kind}}}", slotCard, StringComparison.Ordinal);
        }

        Assert.Contains("ToolTip.Tip=\"{Binding SlotIconTooltip}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Data=\"{Binding SlotIconPathData}\"", slotCard, StringComparison.Ordinal);
        Assert.DoesNotContain("SlotIconBackgroundBrush", slotCard, StringComparison.Ordinal);
        Assert.DoesNotContain("SlotIconBorderBrush", slotCard, StringComparison.Ordinal);
        Assert.DoesNotContain("SlotIconForegroundBrush", slotCard, StringComparison.Ordinal);
        Assert.Contains("SlotIconPathData", viewModel, StringComparison.Ordinal);
        Assert.Contains("SlotIconTooltip", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Avalonia.Media", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Brush.Parse", viewModel, StringComparison.Ordinal);
    }



    /// <summary>Keeps changed/kept meaning while XAML resolves theme-specific segment colors.</summary>
    [Fact]
    public void MemoryCoverageRetainsStateAndThemeNeutralFillRole()
    {
        MemoryCoverageSegmentViewModel kept = new(
            "0x0000-0x0010",
            "Base flash",
            "Kept bytes",
            MemoryCoverageFillRole.Kept,
            20,
            disposition: MemoryWorkflowDisposition.Kept,
            usesBaseFirmwarePattern: true,
            regionGroup: ReplaceRegionGroup.Common,
            displayGroup: ReplaceRegionGroup.Base,
            logicalCoverageGroupId: "slot:reference-base");
        MemoryCoverageSegmentViewModel changed = new(
            "0x0010-0x0020",
            "TP input",
            "Written bytes",
            MemoryCoverageFillRole.Tp,
            20,
            disposition: MemoryWorkflowDisposition.WillWrite,
            observedChange: MemoryObservedChange.Changed);
        MemoryCoverageSegmentViewModel planned = new(
            "0x0010-0x0020",
            "TP input",
            "Planned bytes",
            MemoryCoverageFillRole.Tp,
            20,
            disposition: MemoryWorkflowDisposition.WillReplace,
            text: ShellTextResources.For(ShellLanguage.ChineseTraditional),
            regionGroup: ReplaceRegionGroup.SlaveLeft,
            displayGroup: ReplaceRegionGroup.SlaveLeft,
            logicalCoverageGroupId: "slot:planned");
        MemoryCoverageSegmentViewModel unchanged = new(
            "0x0010-0x0020",
            "TP input",
            "Compared bytes",
            MemoryCoverageFillRole.Tp,
            20,
            disposition: MemoryWorkflowDisposition.WillReplace,
            observedChange: MemoryObservedChange.Unchanged,
            text: ShellTextResources.For(ShellLanguage.ChineseTraditional));
        MemoryCoverageSegmentViewModel reserved = new(
            "0x0020-0x0030",
            "Reserved",
            "Protected bytes",
            MemoryCoverageFillRole.Neutral,
            20,
            regionId: "customer-info");
        MemoryCoverageSegmentViewModel pendingConflict = new(
            "Pending",
            "Base BIN needs attention",
            "Fix the selected base BIN.",
            MemoryCoverageFillRole.Conflict,
            20);

        Assert.False(kept.IsChanged);
        Assert.True(kept.UsesKeptPattern);
        Assert.Equal("Kept", kept.ChangeLabel);
        Assert.True(kept.HasChangeState);
        Assert.Equal(MemoryCoverageFillRole.Kept, kept.FillRole);
        Assert.True(changed.IsChanged);
        Assert.False(changed.UsesKeptPattern);
        Assert.Equal("Changed", changed.ChangeLabel);
        Assert.True(changed.HasChangeState);
        Assert.Contains("Changed", changed.AccessibleDetail, StringComparison.Ordinal);
        Assert.Equal(MemoryCoverageFillRole.Tp, changed.FillRole);
        Assert.False(planned.IsChanged);
        Assert.Equal("將替換", planned.ChangeLabel);
        Assert.True(planned.HasChangeState);
        Assert.False(unchanged.IsChanged);
        Assert.Equal("未變更", unchanged.ChangeLabel);
        Assert.True(unchanged.HasChangeState);
        Assert.False(reserved.UsesKeptPattern);
        Assert.False(reserved.HasChangeState);
        Assert.False(pendingConflict.HasChangeState);
    }

    private static string ExtractDataTemplate(string xaml, string key)
    {
        var document = XDocument.Parse(xaml, LoadOptions.PreserveWhitespace);
        XNamespace xamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement template = new(Assert.Single(document.Descendants(), element =>
            element.Name.LocalName == "DataTemplate" && (string?)element.Attribute(xamlNamespace + "Key") == key));
        foreach (XAttribute declaration in document.Root!.Attributes().Where(attribute => attribute.IsNamespaceDeclaration))
        {
            if (template.Attribute(declaration.Name) is null)
            {
                template.Add(new XAttribute(declaration));
            }
        }
        return template.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Nested item templates must not truncate their outer template or capture its sibling.</summary>
    [Fact]
    public void DataTemplateExtractionPreservesNestedContentAndOuterTailOnly()
    {
        const string source = """
            <ResourceDictionary xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:views="using:Example">
              <DataTemplate x:Key="Outer"><StackPanel><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><TextBlock Text="Nested" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl><views:MemoryCoverageBar ItemsSource="Tail" /></StackPanel></DataTemplate>
              <DataTemplate x:Key="Sibling"><TextBlock Text="Excluded" /></DataTemplate>
            </ResourceDictionary>
            """;
        string template = ExtractDataTemplate(source, "Outer");
        Assert.Contains("Text=\"Nested\"", template, StringComparison.Ordinal);
        Assert.Contains("<views:MemoryCoverageBar ItemsSource=\"Tail\"", template, StringComparison.Ordinal);
        Assert.DoesNotContain("Excluded", template, StringComparison.Ordinal);
        Assert.Equal(2, XElement.Parse(template).DescendantsAndSelf().Count(element => element.Name.LocalName == "DataTemplate"));
    }

    private static string ExtractStyle(string xaml, string selector)
    {
        const string marker = "<Style Selector=\"";
        int searchStart = 0;
        while ((searchStart = xaml.IndexOf(marker, searchStart, StringComparison.Ordinal)) >= 0)
        {
            int valueStart = searchStart + marker.Length;
            int valueEnd = xaml.IndexOf('"', valueStart);
            string value = xaml[valueStart..valueEnd];
            if (value.Split(',', StringSplitOptions.TrimEntries).Contains(selector, StringComparer.Ordinal))
            {
                int end = xaml.IndexOf("</Style>", valueEnd, StringComparison.Ordinal);
                return xaml[searchStart..(end + "</Style>".Length)];
            }

            searchStart = valueEnd + 1;
        }

        throw new Xunit.Sdk.XunitException($"Missing XAML style selector: {selector}");
    }

    private static void AssertIconStyle(
        string styles,
        string iconClass,
        string backgroundToken,
        string borderToken,
        string foregroundToken)
    {
        string borderStyle = ExtractStyle(styles, $"Border.slotTypeIcon.{iconClass}");
        string pathStyle = ExtractStyle(styles, $"Border.slotTypeIcon.{iconClass} Path");
        Assert.Contains(backgroundToken, borderStyle, StringComparison.Ordinal);
        Assert.Contains(borderToken, borderStyle, StringComparison.Ordinal);
        Assert.Contains(foregroundToken, pathStyle, StringComparison.Ordinal);
    }

}
