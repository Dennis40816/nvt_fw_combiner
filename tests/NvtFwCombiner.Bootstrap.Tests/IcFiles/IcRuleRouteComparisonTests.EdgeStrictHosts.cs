// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates successful Common FW contract witnesses from refusal-tolerant measurements.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Reuses interval samples, excluding only versions below the declared Common FW minimum.</summary>
    public static TheoryData<string, byte, byte, byte> EdgeStrictCommonFwCases()
    {
        TheoryData<string, byte, byte, byte> rows = [];
        foreach (TheoryDataRow<string, byte, byte, byte> row in MeasurementCommonFwBoundaries())
        {
            (string ic, byte major, byte minor, byte additional) = row.Data;
            if (major >= 1)
            {
                rows.Add(ic, major, minor, additional);
            }
        }
        Assert.Equal(28, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Both hosts refuse below-floor witnesses and compare complete processed outputs for supported versions.</summary>
        [Theory]
        [MemberData(nameof(EdgeStrictCommonFwCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task EdgeStrictCommonFwHostsEnforceFloorOrMatchOutputs(string ic, byte major, byte minor, byte additional)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("edge-strict-common-fw");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs(ic, major, minor, additional, v2);
            if ((ic is "NT51919" or "NT51929" or "NT51932" or "NT51950" or "NT51951") && major < 2)
            {
                CtrlRamAuthoringSessionPreparation refused = await Comparison.AssertMeasuredCtrlRamOutcomeAsync(
                    ic, IcNumberSelectionTokens.SingleChip, inputs, workspace);
                Assert.False(refused.Succeeded);
                CompositionIssue refusal = Assert.Single(refused.Issues,
                    static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported);
                Assert.Equal($"{ic} Common FW {major}.{minor}.{additional} is below the minimum supported version 2.0.0.", refusal.Message);
                return;
            }

            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden: {ic}/single/Common FW {major}.{minor}.{additional}; success required");

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, IcNumberSelectionTokens.SingleChip, inputs, null, workspace);
        }
    }
}
