using System.Text.Json;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    private static readonly Uri ProductionSharedTemplatesUri = new(
        "avares://NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml");
    private static readonly Uri ProductionMainWindowStylesUri = new(
        "avares://NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowStyles.axaml");

    /// <summary>The real NT51950 golden route keeps complete rows inside the responsive production panel.</summary>
    [AvaloniaTheory]
    [InlineData(430, false, false)]
    [InlineData(430, false, true)]
    [InlineData(430, true, false)]
    [InlineData(430, true, true)]
    [InlineData(360, false, false)]
    [InlineData(360, false, true)]
    [InlineData(360, true, false)]
    [InlineData(360, true, true)]
    public async Task RealNt51950GoldenCtrlRamPanelFitsProductionRail(
        double railWidth, bool useDarkTheme, bool useTraditionalChinese)
    {
        using var workspace = TempWorkspace.Create("ctrlram-golden-panel");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace,
            width: railWidth == 430 ? 1280 : 960, height: 1000,
            dark: useDarkTheme, chinese: useTraditionalChinese);
        await LoadNt51950GoldenCtrlRamInputsAsync(host.Shell, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        OutputLayoutPanel panel = host.Panel;
        OutputLayoutPanelModel model = host.Model;
        Assert.True(host.Shell.Replace.HasCtrlRamFocusLayout);
        Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, panel.Model);
        Assert.NotEmpty(model.LaneLinks);
        Assert.Contains(model.RowSegments, static segment => segment.CtrlRamRegionRole == CtrlRamRegionRole.Nf);
        Assert.All(panel.GetVisualDescendants().OfType<Control>()
            .Where(static control => control.IsEffectivelyVisible && control.Bounds is { Width: > 0, Height: > 0 }),
            control => AssertControlFitsWidth(control, panel));
        AssertVisibleTextDoesNotOverlap(panel);
        Canvas bar = panel.FindControl<Canvas>("LayoutBar")!;
        Assert.NotEmpty(bar.Children);
        Assert.InRange(bar.Bounds.Height, 33.5, 34.5);
        Assert.True(bar.Bounds.Width > 300d);
        Assert.All(model.LaneLinks, static link => Assert.NotNull(link.Zoom));
        MemoryCoverageSegmentViewModel nf = model.RowSegments.First(
            static segment => segment.CtrlRamRegionRole == CtrlRamRegionRole.Nf && segment.IsSelectedForWrite);
        host.AssertDetails(nf);
        host.Capture($"nfc-memory-ctrlram-golden-{railWidth:F0}-{(useDarkTheme ? "dark" : "light")}-{(useTraditionalChinese ? "zh-tw" : "en")}");
    }

    /// <summary>Panel details keep complete range, size, source and preservation text in the production rail.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OutputLayoutDetailsFitProductionRailAndOperateTechnicalDisclosure(
        bool useDarkTheme, bool useTraditionalChinese)
    {
        ShellLanguage language = useTraditionalChinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ShellTextResources text = ShellTextResources.For(language);
        MemoryLayoutPreservationDetail detail = new(
            "diff-nf-0",
            blockIndex: 0,
            MemoryEndpointIdentity.NotApplicable,
            "postbuild-diffdlm",
            new ByteRange(0xB90, 0x870),
            new ByteRange(0x2DC90, 0x870));
        MemoryCoverageSegmentViewModel segment = new(
            "0x2D100-0x2E4FF",
            useTraditionalChinese ? "NF CtrlRAM 刻意保留的完整繁體中文長來源名稱" : "NF CtrlRAM with a deliberately long localized label",
            "Canonical DiffDLM",
            MemoryCoverageFillRole.DiffDlm,
            20,
            disposition: MemoryWorkflowDisposition.WillReplace,
            preservationDetails: [detail],
            text: text,
            rangeStart: 0x2D100,
            rangeEndExclusive: 0x2E500,
            addressRangeLabel: "0x2D100-0x2E4FF",
            lengthLabel: "len 0x1400",
            addressSpaceId: "flash");
        OutputLayoutPanelModel model = new([segment], text: text,
            writeDisposition: MemoryWorkflowDisposition.WillReplace);
        // The existing host insets the panel by 28 px on each side.
        using OutputLayoutPanelTestHost host = new(model, width: 486, dark: useDarkTheme, language: language);
        Assert.InRange(host.Panel.Bounds.Width, 429.5, 430.5);
        Button row = host.Row("1");
        Assert.True(row.Focus(NavigationMethod.Tab));
        host.Key(Key.Right, PhysicalKey.ArrowRight);
        Control body = OutputLayoutPanelTestHost.Body(row);
        Assert.True(body.IsEffectivelyVisible);
        string[] expected = [segment.AddressRangeLabel, "0x1400 (5 KiB)", segment.SourceLabel, segment.PreservationSummary];
        foreach (string value in expected)
        {
            Assert.NotEmpty(value);
            TextBlock block = Assert.Single(body.GetVisualDescendants().OfType<TextBlock>(),
                candidate => candidate.IsEffectivelyVisible && (candidate.Text == value));
            AssertOutputLayoutTextComplete(block, body);
        }
        AssertVisibleTextDoesNotOverlap(body);

        Button technical = host.Technical("1");
        Control disclosure = OutputLayoutPanelTestHost.Body(technical);
        Assert.False(disclosure.IsVisible);
        Assert.True(technical.Focus(NavigationMethod.Tab));
        host.Key(Key.Space, PhysicalKey.Space, " ");
        Assert.True(disclosure.IsEffectivelyVisible);
        Assert.True(technical.IsFocused);
        DiffDlmPreservationDetailViewModel preserved = Assert.Single(segment.PreservationDetails);
        string[] technicalValues = ["flash", segment.Detail, preserved.IcLabel, preserved.BlockLabel,
            preserved.ArtifactRangeLabel, preserved.FlashRangeLabel, preserved.DispositionLabel];
        foreach (string value in technicalValues)
        {
            Assert.NotEmpty(value);
            Assert.Contains(disclosure.GetVisualDescendants().OfType<TextBlock>(),
                candidate => candidate.IsEffectivelyVisible && (candidate.Text == value));
        }
        Assert.All(body.GetVisualDescendants().OfType<TextBlock>().Where(static block => block.IsEffectivelyVisible),
            block => AssertOutputLayoutTextComplete(block, body));
        AssertVisibleTextDoesNotOverlap(body);
        AssertControlFitsWidth(body, host.Panel);
        host.Key(Key.Space, PhysicalKey.Space, " ");
        Assert.False(disclosure.IsVisible);
        Assert.True(technical.IsFocused);
    }

    /// <summary>Input groups keep the transparent inline disclosure, and the old coverage templates stay removed.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void InputGroupInlineDisclosureKeepsTransparentSurface(bool useDarkTheme)
    {
        var inlineDisclosure = new Expander
        {
            Classes = { "inlineDisclosure" },
            Content = new TextBlock { Text = "Visible input group" },
            IsExpanded = true,
        };
        var disclosureHost = new Window
        {
            Width = 430,
            RequestedThemeVariant = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = inlineDisclosure,
        };
        disclosureHost.Styles.Add(new StyleInclude(ProductionMainWindowStylesUri)
        {
            Source = ProductionMainWindowStylesUri,
        });
        disclosureHost.Measure(new Size(430, 1_000));
        disclosureHost.Arrange(new Rect(0, 0, 430, disclosureHost.DesiredSize.Height));
        ISolidColorBrush disclosureSurface = Assert.IsType<ISolidColorBrush>(
            inlineDisclosure.Background,
            exactMatch: false);
        Assert.Equal(Colors.Transparent, disclosureSurface.Color);

        string sharedTemplates = ReadPresentationFile("Resources/MainWindowSharedTemplates.axaml");
        string workflowTemplates = ReadPresentationFile("Resources/MainWindowWorkflowTemplates.axaml");
        Assert.DoesNotContain("ReplaceOutputLayoutPanelTemplate", workflowTemplates, StringComparison.Ordinal);
        Assert.DoesNotContain("<views:MemoryCoverageBar", workflowTemplates, StringComparison.Ordinal);
        XElement slotGroupTemplate = Assert.Single(XDocument.Parse(sharedTemplates).Descendants(),
            element => element.Name.LocalName == "DataTemplate" &&
                element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "FirmwareSlotGroupTemplate"));
        _ = Assert.Single(slotGroupTemplate.Descendants(),
            element => element.Name.LocalName == "Expander" &&
                ((string?)element.Attribute("Classes"))?.Split(' ').Contains("inlineDisclosure", StringComparer.Ordinal) == true);
        Assert.DoesNotContain("ReplaceBaseCoverageGroup.IsExpanded", workflowTemplates, StringComparison.Ordinal);
        Assert.DoesNotContain("MemoryCoverageGroupTemplate", sharedTemplates, StringComparison.Ordinal);
        string mainWindowStyles = ReadPresentationFile("Styles/MainWindowStyles.axaml");
        Assert.Contains(
            "Expander.inlineDisclosure /template/ ToggleButton",
            mainWindowStyles,
            StringComparison.Ordinal);
    }

    private static void AssertOutputLayoutTextComplete(TextBlock block, Control body)
    {
        Assert.True(block.IsEffectivelyVisible);
        Assert.True((block.Bounds.Width > 0) && (block.Bounds.Height > 0), block.Text);
        Assert.NotEmpty(block.TextLayout.TextLines);
        Assert.All(block.TextLayout.TextLines, static line => Assert.False(line.HasCollapsed));
        Assert.InRange(block.TextLayout.WidthIncludingTrailingWhitespace, 1, block.Bounds.Width + 0.5);
        Assert.InRange(block.TextLayout.Height, 1, block.Bounds.Height + 0.5);
        AssertControlFitsWidth(block, body);
        Point origin = Assert.IsType<Point>(block.TranslatePoint(default, body));
        Assert.True((origin.Y >= -0.5) && (origin.Y + block.Bounds.Height <= body.Bounds.Height + 0.5), block.Text);
    }

    /// <summary>Loads the canonical CtrlRAM inputs through the shared inspection path.</summary>
    internal static async Task LoadNt51950GoldenCtrlRamInputsAsync(MainWindowViewModel viewModel, CancellationToken cancellationToken)
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51950-fw200-single-auto-prj-676-20260717");
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.WorkflowSession.SelectedNumber = "single";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("artifactId").GetString() == "expected-output");
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-base",
            CanonicalGoldenTestData.ArtifactPath(baseArtifact),
            cancellationToken);
        var slotsByArtifactId = new Dictionary<string, string>(
            StringComparer.Ordinal)
        {
            ["postbuild-nf-ctrlram"] = "replace-ctrlram-nf",
            ["postbuild-normal-ctrlram"] = "replace-ctrlram-normal",
            ["postbuild-vn-ctrlram"] = "replace-ctrlram-vn",
        };
        foreach (JsonElement artifact in fixtureCase.GetProperty("artifacts").EnumerateArray())
        {
            string? artifactId = artifact.GetProperty("artifactId").GetString();
            if (artifactId is not null && slotsByArtifactId.TryGetValue(artifactId, out string? slotId))
            {
                await viewModel.WorkflowSession.SetSlotFileAsync(
                    slotId,
                    CanonicalGoldenTestData.ArtifactPath(artifact),
                    cancellationToken);
            }
        }

    }

    private static void AssertControlFitsWidth(Control candidate, Control panel)
    {
        Point point = Assert.IsType<Point>(candidate.TranslatePoint(default, panel));
        Assert.True(
            point.X >= -0.5 && point.X + candidate.Bounds.Width <= panel.Bounds.Width + 0.5,
            $"{candidate.GetType().Name} exceeded the 430 px Memory Layout rail: " +
            $"x={point.X:F1}, width={candidate.Bounds.Width:F1}, panel={panel.Bounds.Width:F1}.");
    }

    private static void AssertVisibleTextDoesNotOverlap(Control panel)
    {
        TextBlock[] textBlocks =
            [.. panel.GetVisualDescendants().OfType<TextBlock>()
                .Where(candidate => candidate.IsEffectivelyVisible && candidate.Bounds is { Width: > 0, Height: > 0 })];
        for (int leftIndex = 0; leftIndex < textBlocks.Length; leftIndex++)
        {
            Point? leftOrigin = textBlocks[leftIndex].TranslatePoint(default, panel);
            if (leftOrigin is not { } leftPoint)
            {
                continue;
            }

            var leftBounds = new Rect(leftPoint, textBlocks[leftIndex].Bounds.Size);
            for (int rightIndex = leftIndex + 1; rightIndex < textBlocks.Length; rightIndex++)
            {
                Point? rightOrigin = textBlocks[rightIndex].TranslatePoint(default, panel);
                if (rightOrigin is not { } rightPoint)
                {
                    continue;
                }

                var rightBounds = new Rect(rightPoint, textBlocks[rightIndex].Bounds.Size);
                Rect intersection = leftBounds.Intersect(rightBounds);
                Assert.True(
                    intersection.Width <= 0.5 || intersection.Height <= 0.5,
                    $"Memory Layout text overlapped: '{textBlocks[leftIndex].Text}' {leftBounds} and " +
                    $"'{textBlocks[rightIndex].Text}' {rightBounds}.");
            }
        }
    }
}
