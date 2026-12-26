using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>The shared row renders all proven placements in both languages without adding output eyes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShortInputDisplaysDeclaredOperationsAndCompletePlannedRanges(bool chinese)
    {
        string hash = new('a', 64);
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.WithPrimaryFinding(
            new("source-a", "a", 3, hash, 4, [4], null, null, null)
            {
                DiagnosticEvidence = new("source-a", 3, 4, new ByteRange(0, 4), null),
            }, CompositionIssueCodes.InputSourceViewIncomplete, CompositionIssueSeverity.Error,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, hash, hash,
            new InputSelectionMemberReadiness("a", true, ResolvedChildReadiness.Ready, true, null, null),
            "source-a", AuthoringSlotLifecycle.Error, null, inspection);
        CompositionIssueOccurrence original = Assert.Single(Project([slot]).Occurrences);
        CompositionIssueReference reference = Assert.Single(original.References);
        CompositionIssueLocation[] placements = [
            new(outputWriteKey: new MemoryLayoutOutputWriteKey("copy-dp", new("flash", new ByteRange(8, 4)))),
            new(outputWriteKey: new MemoryLayoutOutputWriteKey("copy-dp-backup", new("flash", new ByteRange(16, 4))))];
        CompositionIssueOccurrence located = new(original.OccurrenceId, original.Severity,
            [new(reference.Cause, reference.Severity, reference.Detail, [.. reference.Locations, .. placements])], original.NavigationTarget);
        MergeIssueProjection projection = new();
        projection.Present(new CompositionIssueSnapshot(Identity, [located], []), ShellTextResources.For(
            chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English));
        IssueListItem row = Assert.Single(projection.Model!.Issues);
        using var host = new IssueListTestHost(projection.Model, selectedKey: row.Key);
        string details = string.Join("\n", row.DetailLines);
        Assert.Contains(chinese ? "作業：copy-dp" : "Operation: copy-dp", details, StringComparison.Ordinal);
        Assert.Contains(chinese ? "預定輸出範圍：flash [0x8, 0xC)" : "Planned output range: flash [0x8, 0xC)", details, StringComparison.Ordinal);
        Assert.Contains(chinese ? "預定輸出範圍：flash [0x10, 0x14)" : "Planned output range: flash [0x10, 0x14)", details, StringComparison.Ordinal);
        Assert.DoesNotContain("[0xB, 0xC)", details, StringComparison.Ordinal);
        Assert.Empty(row.HexLocations);
        Button button = Assert.Single(host.List.GetVisualDescendants().OfType<Button>(), item => (item.CommandParameter as string) == row.Key);
        Assert.Contains("copy-dp-backup", Assert.IsType<string>(ToolTip.GetTip(button)), StringComparison.Ordinal);
        Assert.DoesNotContain(button.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible &&
            block.Text?.Contains("copy-dp-backup", StringComparison.Ordinal) == true);
        Assert.Equal(1L, projection.Model!.ErrorCount);
        projection.Present(new CompositionIssueSnapshot(Identity, [original], []), ShellTextResources.For(
            chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English));
        Assert.DoesNotContain(Assert.Single(projection.Model!.Issues).DetailLines, line =>
            line.Contains(chinese ? "預定輸出範圍" : "Planned output range", StringComparison.Ordinal));
    }
}
