// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the display projection with typed owner inputs, without inspecting firmware.</summary>
public sealed partial class MergeIssueProjectionTests
{
    private static readonly CapabilityRouteIdentity Route = new("SYNTHETIC", ExperienceIds.StandardMerge, "single", "map");
    private static readonly ResolutionToken Token = new("issue-projection");
    private static readonly CompositionIssueSnapshotIdentity Identity = new(
        ExperienceIds.StandardMerge, Route.RouteId, new AuthoringRevision(7), Token, CompositionIssueStage.Authoring);

    /// <summary>Application correlation and membership supply ordering, multiplicity and both navigation aliases.</summary>
    [Fact]
    public void ErrorsPrecedeWarningsAndInputBlockerIsCountedOnce()
    {
        CapabilityActionBlocker blocker = Blocker();
        CompositionIssueSnapshot snapshot = Project([Slot("warning-a"), Slot("error", error: true), Slot("warning-b")], blocker);
        var projection = new MergeIssueProjection();
        projection.Present(snapshot, ShellTextResources.For(ShellLanguage.English));
        IssueListModel model = Assert.IsType<IssueListModel>(projection.Model);
        Assert.Equal([IssueListSeverity.Error, IssueListSeverity.Warning], model.Issues.Select(static item => item.Severity));
        Assert.Equal(1L, model.ErrorCount);
        Assert.Equal(2L, model.WarningCount);
        Assert.Equal([1, 2], model.Issues.Select(static item => item.OccurrenceCount));
        Assert.Equal(3, snapshot.Occurrences.Count);
        Assert.True(projection.SelectSlot("error"));
        string? key = projection.SelectedKey;
        Assert.True(projection.SelectBlocker(blocker));
        Assert.Equal(key, projection.SelectedKey);
        Assert.Contains("warning-a", string.Join(" ", model.Issues[1].DetailLines), StringComparison.Ordinal);
        Assert.Contains("warning-b", string.Join(" ", model.Issues[1].DetailLines), StringComparison.Ordinal);
    }

    /// <summary>A selected member survives a same-scope refresh, then disappears even if its group remains.</summary>
    [Fact]
    public void SelectionTracksOccurrenceRatherThanGroupPosition()
    {
        var projection = new MergeIssueProjection();
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        projection.Present(Project([Slot("a"), Slot("b")]), text);
        Assert.True(projection.SelectSlot("b"));
        string? key = projection.SelectedKey;
        projection.Present(Project([Slot("b"), Slot("a")]), text);
        Assert.Equal(key, projection.SelectedKey);
        projection.Present(Project([Slot("a")]), text);
        Assert.Null(projection.SelectedKey);
        _ = Assert.Single(Assert.IsType<IssueListModel>(projection.Model).Issues);
    }

    /// <summary>Translation retains selection; a new workflow or publication cannot inherit it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LanguageRefreshPreservesSelectionButScopeChangeClearsIt(bool modeChange)
    {
        var projection = new MergeIssueProjection();
        projection.Present(NamingSnapshot(Identity), ShellTextResources.For(ShellLanguage.English));
        projection.SelectedKey = Assert.Single(projection.Model!.Issues).Key;
        Assert.Empty(Assert.Single(projection.Model!.Issues).LocationChips);
        string? key = projection.SelectedKey;
        string sentence = Assert.Single(projection.Model!.Issues).Sentence;
        projection.Present(NamingSnapshot(Identity), ShellTextResources.For(ShellLanguage.ChineseTraditional));
        Assert.Equal(key, projection.SelectedKey);
        Assert.NotEqual(sentence, Assert.Single(projection.Model!.Issues).Sentence);
        CompositionIssueSnapshotIdentity other = modeChange
            ? Identity with { WorkflowId = ExperienceIds.AbMerge }
            : Identity with { Publication = new ResolutionToken("new-publication") };
        projection.Present(NamingSnapshot(other), ShellTextResources.For(ShellLanguage.English));
        Assert.Null(projection.SelectedKey);
        _ = Assert.Single(projection.Model!.Issues);
        projection.Present(null, ShellTextResources.For(ShellLanguage.English));
        Assert.Null(projection.Model);
        CapabilityActionAvailability available = new([]);
        projection.Present(CompositionIssueSnapshotProjector.Project(other, new(other, available), []),
            ShellTextResources.For(ShellLanguage.English));
        Assert.NotNull(projection.Snapshot);
        Assert.Null(projection.Model);
    }

    /// <summary>Opaque messages cannot introduce locations; typed source coordinates remain explicitly source coordinates.</summary>
    [Fact]
    public void LocationTextUsesOnlyTypedCoordinates()
    {
        CompositionIssueSnapshot snapshot = Project([Slot("a")]);
        var projection = new MergeIssueProjection();
        projection.Present(snapshot, ShellTextResources.For(ShellLanguage.English));
        IssueListItem item = Assert.Single(projection.Model!.Issues);
        Assert.Contains(item.LocationChips, static chip => chip.Contains("Source [0x4, 0x6)", StringComparison.Ordinal));
        Assert.DoesNotContain(item.LocationChips, static chip => chip.Contains("Output", StringComparison.Ordinal));
    }

    /// <summary>Informational naming facts remain in the snapshot without entering warning rows or counts.</summary>
    [Fact]
    public void InformationalNamingFactsDoNotBecomeWarnings()
    {
        CompositionIssue info = new("output-naming.dummy-dp", "Informational owner detail.", severity: CompositionIssueSeverity.Info);
        CompositionIssue warning = new("synthetic.naming-warning", "Warning owner detail.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [],
            naming: new(Identity, new CompositionOutputNamePreview("fixture.bin", null, [info, warning])));
        var projection = new MergeIssueProjection();
        projection.Present(snapshot, ShellTextResources.For(ShellLanguage.English));
        Assert.Equal(2, snapshot.Occurrences.Count);
        IssueListItem row = Assert.Single(projection.Model!.Issues);
        Assert.Equal(IssueListSeverity.Warning, row.Severity);
        Assert.Equal(1L, projection.Model.WarningCount);
        Assert.Equal(snapshot.WarningOccurrenceCount, projection.Model.WarningCount);
        Assert.Equal(0L, projection.Model.ErrorCount);
    }

    /// <summary>Confirmation expands warning groups using the list sentence and each member's localized location.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfirmationRowsRetainWarningMultiplicityAndExcludeErrorsAndInformation(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CompositionIssue info = new("output-naming.dummy-dp", "Informational owner detail.", severity: CompositionIssueSeverity.Info);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([new RankedBlocker(0, Blocker())])),
            [Slot("warning-a"), Slot("error", error: true), Slot("warning-b")],
            naming: new(Identity, new CompositionOutputNamePreview("fixture.bin", null, [info])));
        MergeIssueProjection projection = new();
        projection.Present(snapshot, text, LocationName);
        IssueListItem warning = Assert.Single(projection.Model!.Issues, static item => item.Severity == IssueListSeverity.Warning);
        Assert.Equal(2, warning.OccurrenceCount);
        Assert.Equal(1L, projection.Model.ErrorCount);
        IReadOnlyList<OutputConfirmationWarningRow> rows = MergeIssueProjection.FormatWarningRows(snapshot, text, LocationName);
        Assert.Equal(snapshot.WarningOccurrenceCount, rows.Count);
        Assert.Equal(projection.Model.WarningCount, rows.Count);
        Assert.Equal(2, rows.Count);
        Assert.Equal(warning.LocationChips, rows.Select(static row => row.Detail.Split(Environment.NewLine)[0]));
        Assert.Contains(chinese ? "輸入 A" : "Input A", rows[0].Detail, StringComparison.Ordinal);
        Assert.Contains(chinese ? "輸入 B" : "Input B", rows[1].Detail, StringComparison.Ordinal);
        Assert.All(rows, row =>
        {
            Assert.Equal(warning.Sentence, row.Role);
            Assert.Equal(warning.Message!.Action, row.Detail.Split(Environment.NewLine)[1]);
            Assert.Equal("TP_UNIFORM_CONTENT_WARNING", row.Code);
        });
        Assert.DoesNotContain(rows, static row => row.Detail.Contains("error", StringComparison.Ordinal));
        Assert.DoesNotContain(rows, row => row.Role == info.Message || row.Detail == info.Message);

        string? LocationName(string id)
        {
            return id switch
            {
                "warning-a" => chinese ? "輸入 A" : "Input A",
                "warning-b" => chinese ? "輸入 B" : "Input B",
                _ => null,
            };
        }
    }

    private static CompositionIssueSnapshot NamingSnapshot(CompositionIssueSnapshotIdentity identity)
    {
        CapabilityActionAvailability available = new([]);
        CompositionIssue issue = new("synthetic.naming-warning", "Opaque slot x output 0xFFFF message.",
            severity: CompositionIssueSeverity.Warning);
        return CompositionIssueSnapshotProjector.Project(identity, new(identity, available), [],
            naming: new(identity, new CompositionOutputNamePreview("synthetic.bin", null, [issue])));
    }

    private static CompositionIssueSnapshot Project(AuthoringInputSlotStatus[] slots, CapabilityActionBlocker? blocker = null)
    {
        CapabilityActionAvailability availability = new(blocker is null ? [] : [new RankedBlocker(0, blocker)]);
        return CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), slots);
    }

    private static CapabilityActionBlocker Blocker()
    {
        return new(CapabilityActionReadinessIssueCodes.InputBlocked, CapabilityReadinessDimension.Input,
            "error", "Opaque output 0xFFFF message.", CapabilityReadinessNextAction.CorrectInput)
        {
            Cause = new(CompositionIssueSource.Input, "input.source-view.incomplete", "error"),
        };
    }

    private static AuthoringInputSlotStatus Slot(string slot, bool error = false)
    {
        string hash = new('a', 64);
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.WithPrimaryFinding(
            new("source-" + slot, slot, 6, hash, 4, [4], new ByteRange(0, 4), hash, new ByteRange(4, 2)),
            error ? "input.source-view.incomplete" : "TP_UNIFORM_CONTENT_WARNING",
            error ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning,
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes);
        return new(Route, Token, Identity.Revision, hash, hash,
            new InputSelectionMemberReadiness(slot, true, ResolvedChildReadiness.Ready, true, null, null),
            "source-" + slot, error ? AuthoringSlotLifecycle.Error : AuthoringSlotLifecycle.Warning, null, inspection);
    }
}
