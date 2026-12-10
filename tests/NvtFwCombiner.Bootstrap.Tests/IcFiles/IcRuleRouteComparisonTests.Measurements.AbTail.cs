// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures source-envelope tails after the real AB processor has run.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Nonstandard DP length preserves every sentinel tail byte in Preview and committed Build.</summary>
        [Theory]
        [InlineData("NT51950", "single", 1, 0x84, 0x80000)]
        [InlineData("NT51950", "single", 1, SyntheticAbFormatFamily.PrimaryRaw, 0x80000)]
        [InlineData("NT51950", "cascade", 2, 0x84, 0x100000)]
        [InlineData("NT51950", "cascade", 2, SyntheticAbFormatFamily.PrimaryRaw, 0x100000)]
        [InlineData("NT51951", null, 1, 0x84, 0x100000)]
        [InlineData("NT51951", null, 1, SyntheticAbFormatFamily.PrimaryRaw, 0x100000)]
        public async Task MeasurementAbEnvelopeTailHostsMatchV2(string ic, string? topology, byte count, byte format,
            int templateCapacity)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("measure-ab-envelope-tail");
            byte[] dp = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(templateCapacity + 0x101, 0x63);
            dp.AsSpan(templateCapacity).Fill(0xA7);
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpAbInput] = dp,
                [CompositionAddressSpaceIds.TpAInput] = AbMergeFormatRuntimeTests.CreateTp(format, count),
                [CompositionAddressSpaceIds.TpBInput] = AbMergeFormatRuntimeTests.CreateTp(format, count),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            Comparison.CapturedOutput.WriteLine("synthetic: existing pattern/format builders; output-image tail [templateCapacity, DP.length); not Golden");

            (CompositionRunResult preview, CompositionRunResult build) = await Comparison.AssertMeasuredAbHostsEqualAsync(
                ic, topology, paths, AbMergeDpMode.Normal, workspace, format == SyntheticAbFormatFamily.PrimaryRaw);

            Assert.Equal(dp.Length, preview.OutputBytes.Length);
            Assert.Equal(dp.Length, build.OutputBytes.Length);
            Assert.Equal(dp[templateCapacity..], preview.OutputBytes.Span[templateCapacity..].ToArray());
            Assert.Equal(dp[templateCapacity..], build.OutputBytes.Span[templateCapacity..].ToArray());
        }
    }
}
