// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Warnings remain diagnostic evidence when a later operation fails without an error issue.</summary>
public sealed partial class ExclusiveMergeProjectionTests
{
    /// <summary>An issue-free processor failure never borrows an earlier warning's code, subject or payload.</summary>
    [Fact]
    public async Task EqualOverlapWarningCannotBecomeTerminalFailureWithoutErrorIssues()
    {
        CompositionOperation merge = CompositionOperation.ExclusiveMerge("merge", 0, "output",
            [new ExclusiveMergeSlot("a", "a", new ByteRange(0, 1), new ByteRange(4, 1)),
                new ExclusiveMergeSlot("b", "b", new ByteRange(0, 1), new ByteRange(4, 1))],
            OverlapPolicy.Reject, "Declared slots");
        CompositionOperation processor = CompositionOperation.RunExternalProcessor("processor", 1, "output",
            new ByteRange(0, 1),
            new ExternalProcessorInvocation("processor", "tool", [new ByteRange(0, 1)], [new ByteRange(0, 1)]),
            OverlapPolicy.Reject, "Declared processor");
        CompositionPlan plan = new(ImageInitialization.Blank("output", 8, 0),
            [new AddressSpace("output", 8, AddressSpaceMutability.Mutable),
                new AddressSpace("a", 1, AddressSpaceMutability.Immutable),
                new AddressSpace("b", 1, AddressSpaceMutability.Immutable)],
            [merge, processor]);
        CompositionExecutionInput input = new(new Dictionary<string, byte[]> { ["a"] = [7], ["b"] = [7] });

        CompositionExecutionResult execution = await CompositionEngine.ExecuteAsync(plan, input,
            static (_, _, _, _, _) => ValueTask.FromResult(CompositionExternalProcessorResult.Failed([])),
            TestContext.Current.CancellationToken);
        RuleRunResult.Failed result = RuleRunApplicationStages.ProjectExecutionFailure(execution, "rule");

        Assert.Equal(CompositionExecutionStatus.Failed, execution.Status);
        CompositionIssue warning = Assert.Single(execution.Issues);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeEqualValues, warning.Code);
        Assert.Equal("merge", warning.OperationId);
        Assert.NotNull(warning.ExclusiveMergeOverlap);
        Assert.Equal("rule.execute.failed", result.Code);
        Assert.Equal("rule", result.Subject);
        Assert.Null(result.ExclusiveMergeOverlap);
        Assert.Empty(result.MessageArguments);
    }
}
