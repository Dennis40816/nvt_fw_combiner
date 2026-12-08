// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the UI inspection entry before an exact Standard Merge capability is retained.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Unbound canonical TP and DP captures retain V2 admission and metadata in the public batch.</summary>
        [Theory]
        [InlineData("NT51950", "51950", "51950-dp-256k")]
        [InlineData("NT51951", "51951", "51951-dp-512k")]
        public async Task StandardMerge5195xDiscoveryInspectionMatchesV2(string ic, string referenceIc, string caseId)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            using TempWorkspace workspace = TempWorkspace.Create("standard-discovery-inspection-parity");
            JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc, caseId);
            Dictionary<string, byte[]> bytes = V2StandardMergeGoldenTestSupport.ReadInputs(golden.GetProperty("inputs"));
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            await AssertStandard5195xInspectionEqualAsync(ic, v2, current, paths, null, null);
        }
    }
}
