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
        /// <summary>Every in-contract interval witness must succeed on both hosts and compare complete processed outputs.</summary>
        [Theory]
        [MemberData(nameof(EdgeStrictCommonFwCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task EdgeStrictCommonFwHostsMustSucceed(string ic, byte major, byte minor, byte additional)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("edge-strict-common-fw");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs(ic, major, minor, additional, v2);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden: {ic}/single/Common FW {major}.{minor}.{additional}; success required");

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, IcNumberSelectionTokens.SingleChip, inputs, null, workspace);
        }
    }
}
