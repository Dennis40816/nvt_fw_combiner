// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Application carries the canonical overlap and operation facts without rebuilding firmware semantics.</summary>
public sealed class ExclusiveMergeProjectionTests
{
    /// <summary>The terminal result retains the exact Domain payload, stable message code and arguments.</summary>
    [Fact]
    public void FailedRuleRunRetainsTypedOverlapAndMessageArguments()
    {
        CompositionExecutionResult execution = ConflictingExecution();
        ExclusiveMergeOverlapFailure payload = Assert.IsType<ExclusiveMergeOverlapFailure>(
            Assert.Single(execution.Issues).ExclusiveMergeOverlap);

        RuleRunResult.Failed result = RuleRunApplicationStages.ProjectExecutionFailure(execution, "fallback");

        Assert.Same(payload, result.ExclusiveMergeOverlap);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, result.Code);
        Assert.Equal("merge", result.Subject);
        Assert.Equal("output", result.MessageArguments["targetSpaceId"]);
        Assert.Equal("1", result.MessageArguments["totalRangeCount"]);
        Assert.Equal(new ByteRange(4, 1), Assert.Single(payload.Ranges).Range);
        Assert.Equal(["left", "right"], payload.Ranges[0].SlotIds);
    }

    /// <summary>An input warning cannot hide the actual typed overlap terminal cause.</summary>
    [Fact]
    public void OverlapCodeTakesPrecedenceOverEarlierInputWarning()
    {
        CompositionExecutionResult failed = ConflictingExecution();
        CompositionExecutionResult execution = CompositionExecutionResult.Failed(
            [new CompositionIssue("warning", "Input warning", severity: CompositionIssueSeverity.Warning), .. failed.Issues]);

        RuleRunResult.Failed result = RuleRunApplicationStages.ProjectExecutionFailure(execution, "fallback");

        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, result.Code);
        Assert.Same(failed.Issues[0].ExclusiveMergeOverlap, result.ExclusiveMergeOverlap);
    }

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
    }

    private static CompositionExecutionResult ConflictingExecution()
    {
        CompositionOperation operation = CompositionOperation.ExclusiveMerge("merge", 0, "output",
            [new ExclusiveMergeSlot("left", "a", new ByteRange(0, 1), new ByteRange(4, 1)),
                new ExclusiveMergeSlot("right", "b", new ByteRange(0, 1), new ByteRange(4, 1))],
            OverlapPolicy.Reject, "Declared slots");
        CompositionPlan plan = new(ImageInitialization.Blank("output", 16, 0),
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable),
                new AddressSpace("a", 1, AddressSpaceMutability.Immutable), new AddressSpace("b", 1, AddressSpaceMutability.Immutable)],
            [operation]);
        return CompositionEngine.Execute(plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["a"] = [1], ["b"] = [1] }));
    }
}
