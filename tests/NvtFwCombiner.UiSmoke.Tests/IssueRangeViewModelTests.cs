using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Current-issue projection preserves typed geometry and zero edit authority.</summary>
public sealed class IssueRangeViewModelTests
{
    /// <summary>The closed profile and host have no edit adapter, jump, search, or comparison source.</summary>
    [Fact]
    public void ProfileHasOnlyInspectionSelectionAndRangeScrollAuthority()
    {
        HexViewportCapabilityProfile profile = HexViewportCapabilityProfile.IssueRange;
        Assert.Equal(HexViewportColumn.Address | HexViewportColumn.Hexadecimal | HexViewportColumn.Ascii, profile.Columns);
        Assert.Equal(HexViewportInteraction.Inspect | HexViewportInteraction.Select, profile.Interaction);
        Assert.Equal(HexViewportNavigation.RangeScroll, profile.Navigation);
        Assert.Equal(HexViewportComparison.None, profile.Comparison);
        Assert.Equal(HexViewportDecorationCapability.None, profile.Decorations);
        Assert.Equal(12, profile.InitialRows);
        Assert.Equal(28, profile.MaximumRows);
        Assert.Collection(Assert.Single(typeof(IssueRangeViewModel).GetConstructors()).GetParameters(),
            parameter => Assert.Equal(typeof(CompositionIssueSnapshot), parameter.ParameterType),
            parameter => Assert.Equal(typeof(CompositionIssueOccurrenceId), parameter.ParameterType),
            parameter => Assert.Equal(typeof(AuthoringIssueBytes), parameter.ParameterType));
    }

    /// <summary>A forbidden source cannot inject comparison bytes or edit/search decorations.</summary>
    [Theory]
    [InlineData(null, (int)HexViewportCellDecoration.Search)]
    [InlineData(null, (int)HexViewportCellDecoration.DataChange)]
    [InlineData(null, (int)HexViewportCellDecoration.StructuralChange)]
    [InlineData((byte)2, (int)HexViewportCellDecoration.None)]
    public void SnapshotRejectsForbiddenPlaneAndDecorations(byte? comparison, int decoration)
    {
        HexViewportRow row = new(0, [new HexViewportCell(0, 1, comparison, (HexViewportCellDecoration)decoration)]);
        _ = Assert.Throws<ArgumentException>(() => new HexViewportSnapshot(
            HexViewportCapabilityProfile.IssueRange, "input", 1, 0, [row], 0, false));
    }

    /// <summary>Missing prefix and suffix never move the original start or invent bytes.</summary>
    [Fact]
    public void PartialIntersectionRetainsMissingStartAndArtifactIdentity()
    {
        ByteRange original = new(10, 30);
        AuthoringIssueBytes result = Result(original, new ByteRange(15, 2), AuthoringIssueBytesStatus.Partial);
        IssueRangeViewModel viewModel = Create(result);
        Assert.Same(result, viewModel.Result);
        Assert.Same(result.Location, viewModel.Location);
        Assert.Equal(result.FileStamp, viewModel.Artifact);
        Assert.Equal("input", viewModel.AddressSpaceId);
        Assert.Equal(original, viewModel.OriginalRange);
        Assert.Equal(new ByteRange(15, 2), viewModel.AvailableRange);
        Assert.Equal([new ByteRange(10, 5), new ByteRange(17, 23)], viewModel.MissingRanges);
        Assert.Equal(10, viewModel.ViewportSnapshot.SelectedAddress);
        Assert.True(viewModel.IsSelectedByteMissing);
        Assert.False(viewModel.ViewportSnapshot.TryGetVisibleCell(10, out _));
        Assert.Equal([15L, 16L], viewModel.ViewportSnapshot.Rows.SelectMany(row => row.Cells).Select(cell => cell.Address));
        Assert.Equal(result.Bytes.ToArray(), viewModel.ViewportSnapshot.Rows.SelectMany(row => row.Cells).Select(cell => cell.PrimaryValue));
    }

    /// <summary>Every empty result retains its exact Application reason, including absent output.</summary>
    [Theory]
    [InlineData(AuthoringIssueBytesStatus.NoOutputBytes)]
    [InlineData(AuthoringIssueBytesStatus.RangeUnavailable)]
    [InlineData(AuthoringIssueBytesStatus.SourceUnreadable)]
    [InlineData(AuthoringIssueBytesStatus.BytesUnavailable)]
    [InlineData(AuthoringIssueBytesStatus.SlotMismatch)]
    [InlineData(AuthoringIssueBytesStatus.AddressSpaceMismatch)]
    [InlineData(AuthoringIssueBytesStatus.SelectionChanged)]
    public void NoBytesKeepsOriginalLocationAndTypedReason(AuthoringIssueBytesStatus status)
    {
        AuthoringIssueBytes result = Result(new ByteRange(100, 20), null, status);
        IssueRangeViewModel viewModel = Create(result);
        Assert.Equal(status, viewModel.Status);
        Assert.Equal(100, viewModel.ViewportSnapshot.SelectedAddress);
        Assert.True(viewModel.IsSelectedByteMissing);
        Assert.Equal([new ByteRange(100, 20)], viewModel.MissingRanges);
        Assert.Empty(viewModel.ViewportSnapshot.Rows);
        Assert.Null(viewModel.AvailableRange);
        Assert.Equal(status == AuthoringIssueBytesStatus.NoOutputBytes, viewModel.Location.OutputRange is not null);
    }

    /// <summary>Every scope field participates in current-publication validation.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void StaleIdentityIsRejected(int component)
    {
        AuthoringIssueBytes result = Result(new ByteRange(0, 2), new ByteRange(0, 2));
        CompositionIssueSnapshot current = Publication(result);
        CompositionIssueSnapshotIdentity identity = component switch
        {
            0 => result.Identity with { Revision = result.Identity.Revision.Next() },
            1 => result.Identity with { WorkflowId = "other-workflow" },
            2 => result.Identity with { RouteId = "other-route" },
            3 => result.Identity with { Publication = new ResolutionToken("other-publication") },
            4 => result.Identity with { Stage = CompositionIssueStage.Preview },
            _ => result.Identity with { RunId = "old-run" },
        };
        AuthoringIssueBytes stale = new(identity, result.Location, result.Status, availableRange: result.AvailableRange, bytes: result.Bytes);
        _ = Assert.Throws<ArgumentException>(() => new IssueRangeViewModel(current, current.Occurrences[0].OccurrenceId, stale));
    }

    /// <summary>A current publication does not admit a foreign occurrence or unpublished location.</summary>
    [Fact]
    public void ForeignOccurrenceAndLocationAreRejected()
    {
        AuthoringIssueBytes result = Result(new ByteRange(0, 2), new ByteRange(0, 2));
        CompositionIssueSnapshot current = Publication(result);
        CompositionIssueOccurrenceId occurrence = current.Occurrences[0].OccurrenceId;
        CompositionIssueOccurrenceId foreign = occurrence with { Cause = occurrence.Cause with { SubjectId = "other" } };
        AuthoringIssueBytes otherLocation = Result(new ByteRange(4, 2), new ByteRange(4, 2));
        _ = Assert.Throws<ArgumentException>(() => new IssueRangeViewModel(current, foreign, result));
        _ = Assert.Throws<ArgumentException>(() => new IssueRangeViewModel(current, occurrence, otherLocation));
    }

    /// <summary>Materialization stays at twelve rows regardless of original range length or scroll position.</summary>
    [Theory]
    [InlineData(1024L)]
    [InlineData(long.MaxValue)]
    public void RangeScrollIsBoundedByCountsAndOriginalGeometry(long length)
    {
        IssueRangeViewModel viewModel = Create(Result(new ByteRange(0, length), new ByteRange(0, 1024), AuthoringIssueBytesStatus.Partial));
        Assert.Equal(12, viewModel.ViewportSnapshot.Rows.Count);
        Assert.Equal(192, viewModel.ViewportSnapshot.Rows.Sum(row => row.Cells.Count));
        viewModel.ViewportInteractionCommand.Execute(new HexViewportInteractionIntent(HexViewportInteractionTrigger.Scroll, null, default, int.MaxValue));
        Assert.Equal(Math.Min(int.MaxValue, viewModel.RangeScrollMaximum), viewModel.RangeScrollRow);
        Assert.InRange(viewModel.ViewportSnapshot.Rows.Count, 0, 12);
        Assert.All(viewModel.ViewportSnapshot.Rows.SelectMany(row => row.Cells), cell => Assert.True(viewModel.OriginalRange.Contains(cell.Address)));
        viewModel.ViewportInteractionCommand.Execute(new HexViewportInteractionIntent(HexViewportInteractionTrigger.Scroll, null, default, int.MinValue));
        Assert.Equal(0, viewModel.RangeScrollRow);
        Assert.Equal(12, viewModel.ViewportSnapshot.Rows.Count);
    }

    /// <summary>Activation, context actions and out-of-range selections grant no mutation or navigation.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ForbiddenIntentsKeepSnapshotAndBytes(int action)
    {
        IssueRangeViewModel viewModel = Create(Result(new ByteRange(10, 2), new ByteRange(10, 2)));
        HexViewportSnapshot before = viewModel.ViewportSnapshot;
        HexViewportInteractionTrigger trigger = action switch
        {
            0 => HexViewportInteractionTrigger.Activate,
            1 => HexViewportInteractionTrigger.Context,
            2 => HexViewportInteractionTrigger.StructuralContext,
            _ => HexViewportInteractionTrigger.Select,
        };
        viewModel.ViewportInteractionCommand.Execute(new HexViewportInteractionIntent(trigger, 900, default));
        Assert.Same(before, viewModel.ViewportSnapshot);
        Assert.Equal(new byte[2], viewModel.Result.Bytes.ToArray());
    }

    private static AuthoringIssueBytes Result(ByteRange original, ByteRange? available,
        AuthoringIssueBytesStatus status = AuthoringIssueBytesStatus.Available)
    {
        CompositionIssueSnapshotIdentity identity = new("workflow", "route", new AuthoringRevision(1), new ResolutionToken("publication"), CompositionIssueStage.Authoring);
        CompositionIssueLocation location = status == AuthoringIssueBytesStatus.NoOutputBytes
            ? new("output", outputRange: original) : new("input", "slot", sourceRange: original);
        return new AuthoringIssueBytes(identity, location, status, FileStamp.FromBytes([1, 2, 3]), available,
            new byte[checked((int)(available?.Length ?? 0))]);
    }

    private static CompositionIssueSnapshot Publication(AuthoringIssueBytes result)
    {
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, "synthetic", "slot");
        CompositionIssueReference reference = new(cause, CompositionIssueSeverity.Warning, new CompositionIssueInputDetail(null, default), [result.Location]);
        CompositionIssueOccurrence occurrence = new(new CompositionIssueOccurrenceId(result.Identity, cause), CompositionIssueSeverity.Warning, [reference], null);
        return new CompositionIssueSnapshot(result.Identity, [occurrence], []);
    }

    private static IssueRangeViewModel Create(AuthoringIssueBytes result)
    {
        CompositionIssueSnapshot current = Publication(result);
        return new IssueRangeViewModel(current, current.Occurrences[0].OccurrenceId, result);
    }
}
