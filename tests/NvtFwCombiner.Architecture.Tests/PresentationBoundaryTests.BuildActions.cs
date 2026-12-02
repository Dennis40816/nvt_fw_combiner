namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class PresentationBoundaryTests
{
    /// <summary>The floating Build actions exist once; every page hosts that control instead of copying its markup.</summary>
    [Fact]
    public void FloatingBuildActionsHaveOneDefinition()
    {
        string presentation = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Presentation.Avalonia");
        string[] markup =
        [
            .. Directory.EnumerateFiles(presentation, "*.axaml", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(presentation, path).Replace('\\', '/'))
                .Where(static path => !path.StartsWith("bin/", StringComparison.Ordinal) &&
                    !path.StartsWith("obj/", StringComparison.Ordinal) &&
                    !path.StartsWith("Styles/", StringComparison.Ordinal))
                .Where(path => File.ReadAllText(Path.Combine(presentation, path)) is string text &&
                    (text.Contains("buildRailAction", StringComparison.Ordinal) ||
                     text.Contains("outputRailAction", StringComparison.Ordinal))),
        ];

        Assert.Equal(["Views/BuildActions.axaml"], markup);
    }
}
