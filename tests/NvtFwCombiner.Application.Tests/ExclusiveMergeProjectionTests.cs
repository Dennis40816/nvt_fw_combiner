// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Application carries the canonical overlap and operation facts without rebuilding firmware semantics.</summary>
public sealed partial class ExclusiveMergeProjectionTests
{
    /// <summary>Operation reports preserve every slot, exact declared write union and provenance.</summary>
    [Fact]
    public void PlanningReportPreservesSlotsWriteAuthorityAndProvenance()
    {
        OperationProvenance provenance = OperationProvenance.RuntimeGeneralMapping("mapping");
        CompositionOperation operation = CompositionOperation.ExclusiveMerge("merge", 3, "output",
            [new ExclusiveMergeSlot("left", "a", new ByteRange(2, 2), new ByteRange(4, 2)),
                new ExclusiveMergeSlot("right", "b", new ByteRange(0, 1), new ByteRange(10, 1))],
            OverlapPolicy.Reject, "Declared slots", provenance);

        OperationRunSummary summary = CompositionRunService.ToPlanningOperationSummary(operation);

        Assert.Equal(CompositionOperationKind.ExclusiveMerge, summary.Kind);
        Assert.Same(provenance, summary.Provenance);
        Assert.Equal(operation.ExclusiveMergeSlots, summary.ExclusiveMergeSlots);
        Assert.Equal<ByteRange>([new(4, 2), new(10, 1)], Assert.IsType<IReadOnlyList<ByteRange>>(summary.ExclusiveMergeWriteRanges, exactMatch: false));
        Assert.Null(summary.SourceSpaceId);
        Assert.Null(summary.SourceRange);
    }

    /// <summary>Older operations expose no invented exclusive merge metadata.</summary>
    [Fact]
    public void OlderPlanningReportsHaveNoExclusiveMergeFacts()
    {
        CompositionOperation operation = CompositionOperation.FillRange("fill", 0, "output",
            new ByteRange(0, 1), 0, OverlapPolicy.Reject, "Fill");

        OperationRunSummary summary = CompositionRunService.ToPlanningOperationSummary(operation);

        Assert.Null(summary.ExclusiveMergeSlots);
        Assert.Null(summary.ExclusiveMergeWriteRanges);
        Assert.Null(summary.Issues);
    }

    /// <summary>Unrelated legacy issues retain their original JSON shape without null overlap fields.</summary>
    [Fact]
    public void OlderReportIssuesOmitExclusiveMergeArguments()
    {
        CompositionIssue issue = new("legacy.warning", "Legacy warning", severity: CompositionIssueSeverity.Warning);
        CompositionRunReport report = new("run", "profile", "1.0.0", "NT-SYNTHETIC", "mode", "experience",
            CompositionKind.Merge, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, [], [], [], [issue],
            new OutputArtifactSummary("empty.bin", 0,
                "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", committed: false));
        CompositionRunResult result = new(CompositionExecutionStatus.Succeeded, ReadOnlyMemory<byte>.Empty,
            report, null, null, null, null, null);

        using JsonDocument json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement serialized = json.RootElement.GetProperty("Issues")[0];

        Assert.Equal(["Code", "Message", "Severity", "OperationId"], serialized.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(issue.Code, serialized.GetProperty("Code").GetString());
        Assert.Equal(issue.Message, serialized.GetProperty("Message").GetString());
        Assert.Equal(issue.Severity, serialized.GetProperty("Severity").GetString());
    }
}
