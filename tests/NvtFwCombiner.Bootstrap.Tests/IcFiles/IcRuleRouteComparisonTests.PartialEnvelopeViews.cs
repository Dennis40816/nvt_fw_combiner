// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks physical views against independently compiled V2 envelope contracts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Only extended containers lose full-container physical views; canonical slices remain complete.</summary>
        [Theory]
        [InlineData("NT51950", 1, false)]
        [InlineData("NT51950", 1, true)]
        [InlineData("NT51950", 2, false)]
        [InlineData("NT51950", 2, true)]
        [InlineData("NT51951", 1, false)]
        [InlineData("NT51951", 1, true)]
        [InlineData("NT51951", 2, false)]
        [InlineData("NT51951", 2, true)]
        public async Task PartialEnvelopePhysicalViewsRetainTheCompleteV2Contract(string ic, int count, bool extended)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("partial-envelope-views");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(ic, count, workspace);
            byte[] seed = inputs[CompositionSlotIds.ReplaceBase];
            inputs[CompositionSlotIds.ReplaceBase] = extended ? [.. seed, seed[^1]] : seed;
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            AbCtrlRamDraftState draft = new(AbCtrlRamBankSelection.Both);
            string number = SyntheticAbIcNumber(ic, count);
            CompiledComposition expected = Assert.IsType<ResolvedCapability>(
                PrepareCtrlRamHost(v2, ic, number, paths, inputs, draft).ExactCapability).CompiledComposition;
            CompiledComposition actual = Assert.IsType<ResolvedCapability>(
                PrepareCtrlRamHost(current, ic, number, paths, inputs, draft).ExactCapability).CompiledComposition;

            Assert.Equal(extended ? 7 : 9, expected.V2Details.RegionAccessContract.ResolvedViews.Count);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.V2Details.RegionAccessContract,
                actual.V2Details.RegionAccessContract, "RegionAccessContract"));
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
        }
    }
}
