namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class PresentationBoundaryTests
{
    /// <summary>The floating Build actions exist once; every page hosts that control instead of copying its markup.</summary>
    [Fact]
    public void FloatingBuildActionsHaveOneDefinition()
    {
        Assert.Equal(["Views/BuildActions.axaml"], PageMarkupContaining("buildRailAction", "outputRailAction"));
    }

    /// <summary>
    /// The floating inspection status exists once. Merge and Replace host that control; no view declares the
    /// status card, its Collapse button or its reopen button again.
    /// </summary>
    [Fact]
    public void FloatingInspectionStatusHasOneDefinition()
    {
        Assert.Equal(["Views/InspectionStatusCard.axaml"],
            PageMarkupContaining("InspectionStatusCollapseLabel", "InspectionStatusOpenLabel"));
        // The status template has one definition and two users: the blocking surface and the floating card.
        Assert.Equal(
            [
                "Resources/MainWindowSharedTemplates.axaml",
                "Views/ForegroundLoadingSurface.axaml",
                "Views/InspectionStatusCard.axaml",
            ],
            PageMarkupContaining("ForegroundLoadingStatusTemplate"));
    }

    private static string[] PageMarkupContaining(params string[] markers)
    {
        string presentation = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Presentation.Avalonia");
        return
        [
            .. Directory.EnumerateFiles(presentation, "*.axaml", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(presentation, path).Replace('\\', '/'))
                .Where(static path => !path.StartsWith("bin/", StringComparison.Ordinal) &&
                    !path.StartsWith("obj/", StringComparison.Ordinal) &&
                    !path.StartsWith("Styles/", StringComparison.Ordinal))
                .Where(path => File.ReadAllText(Path.Combine(presentation, path)) is string text &&
                    markers.Any(marker => text.Contains(marker, StringComparison.Ordinal)))
                .Order(StringComparer.Ordinal),
        ];
    }
}
