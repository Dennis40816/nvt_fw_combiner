// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires released IC compositions to execute the same complete output and ranges as V2.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    internal static async Task AssertReleasedCompositionAsync(CompiledComposition expected, CompiledComposition actual,
        CompositionExecutionInput input, int? count)
    {
        Assert.Empty(CompositionDifferences(expected, actual));
        CompositionExecutionResult left = await IcRuleGoldenExecutionTests.ExecutePlanAsync(
            expected.Plan, input, count, $"released-v2-{Guid.NewGuid():N}");
        CompositionExecutionResult right = await IcRuleGoldenExecutionTests.ExecutePlanAsync(
            actual.Plan, input, count, $"released-ic-{Guid.NewGuid():N}");

        Assert.True(left.Status == CompositionExecutionStatus.Succeeded, CompositionExecutionTestSupport.FormatIssues(left.Issues));
        Assert.True(right.Status == CompositionExecutionStatus.Succeeded, CompositionExecutionTestSupport.FormatIssues(right.Issues));
        Assert.Empty(left.Issues);
        Assert.Empty(right.Issues);
        Assert.Equal(left.OutputBytes.ToArray(), right.OutputBytes.ToArray());
        Assert.Equal(IcRuleComparisonProducts.HashBytes(left.OutputBytes.Span), IcRuleComparisonProducts.HashBytes(right.OutputBytes.Span));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(left.Mutations, right.Mutations, "execution.mutations"));
    }

    private static async Task AssertReleasedBankCompilationAsync(CapabilityRouteIdentity identity,
        V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, CompiledComposition actual)
    {
        CompiledComposition expected = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require()
            .Compile(BankSelectionSourceRequests(prepared, request)).Require();
        await AssertReleasedCompositionAsync(expected, actual,
            prepared.CreateExecutionInput(BankComparisonSources(prepared)), request.Topology.ChipCount);
    }
}
