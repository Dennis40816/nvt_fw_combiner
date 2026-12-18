using System.Text.Json;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    private static readonly Uri ProductionSharedTemplatesUri = new(
        "avares://NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml");
    private static readonly Uri ProductionMainWindowStylesUri = new(
        "avares://NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowStyles.axaml");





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


}
