using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Canonical General authoring boundary tests.</summary>
public sealed class WorkbenchGeneralAuthoringTests
{
    /// <summary>Non-range mapping invariants remain structured authoring issues.</summary>
    [Fact]
    public void GeneralMergeInvalidAlignmentReturnsIssue()
    {
        AuthoringMappingState state = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "mapping-1",
            "input.bin",
            "0",
            "0",
            "1",
            alignment: 0);

        bool created = GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft(
            [state],
            out GeneralMappingDraftState? draft,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.False(created);
        Assert.Null(draft);
        Assert.Contains(issues, static issue => issue.Code == CompositionPlanningIssueCodes.GeneralMergeRangeInvalid);
    }

    /// <summary>Only the compiler accepts a choice of operation or policy. It refuses non-copy and non-reject inputs.</summary>
    [Theory]
    [InlineData(ExplicitMappingOperationKind.ReplaceRange, OverlapPolicy.Reject)]
    [InlineData((ExplicitMappingOperationKind)int.MaxValue, OverlapPolicy.Reject)]
    [InlineData(ExplicitMappingOperationKind.CopyRange, (OverlapPolicy)int.MaxValue)]
    public void GeneralMergeRejectsReplaceOperationOrInvalidPolicy(ExplicitMappingOperationKind kind, OverlapPolicy overlap)
    {
        ExplicitMapping mapping = new("mapping-1", 100, kind, "input", new ByteRange(0, 1),
            CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 1), overlap, 1, "Replace explicit mapping.");
        V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(1),
            [new V2ExplicitMappingInputBinding("input", "source", 1)], [mapping]);
        List<CompositionIssue> issues = [];

        CompositionPlan? plan = GeneralRuleLowering.LowerRuleLogicalOutput("source", request, issues);

        Assert.Null(plan);
        CompositionIssue issue = Assert.Single(issues, static item => item.OperationId == "mapping-1");
        Assert.Equal("profile.v2.logical.mapping-invalid", issue.Code);
        Assert.Equal("mapping-1", issue.OperationId);
        Assert.Equal("Logical-output mappings must be uniquely ordered aligned CopyRange writes to the logical output with reject overlap.",
            issue.Message);
    }
}
