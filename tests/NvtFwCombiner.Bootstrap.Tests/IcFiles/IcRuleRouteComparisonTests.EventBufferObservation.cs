// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares production Standard-candidate Event Buffer consensus with V2.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Common and Desay observations survive IC source switching and reject stale or misplaced reads.</summary>
        [Theory]
        [InlineData("NT51950", 0x97, "valid")]
        [InlineData("NT51950", 0x84, "valid")]
        [InlineData("NT51951", 0x97, "valid")]
        [InlineData("NT51951", 0x84, "valid")]
        [InlineData("NT51950", 0x97, "wrong-start")]
        [InlineData("NT51950", 0x97, "missing-marker")]
        [InlineData("NT51950", 0x97, "foreign-token")]
        [InlineData("NT51950", 0x97, "stale-token")]
        public async Task EventBufferConsensusMatchesV2Async(string ic, byte format, string scenario)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(scenario);
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true);
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(format, 1);
            tp[0x3600C] = format;
            FirmwareArtifactClassificationResolver expectedResolver = new(v2.Catalog, v2.Compiler);
            FirmwareArtifactClassificationResolver actualResolver = new(current.Catalog, current.Compiler);
            ResolutionToken expectedToken = v2.Catalog.GetCurrentSnapshot().ResolutionToken;
            ResolutionToken actualToken = current.Catalog.GetCurrentSnapshot().ResolutionToken;
            long start = scenario == "wrong-start" ? 0x36001 : 0x36000;
            MutateEventBufferConsensusInput(scenario, tp, v2, current, ref expectedToken, ref actualToken);

            byte? expected = expectedResolver.ReadCommonEventBufferFormatForTp(ic, expectedToken, tp, start);
            byte? actual = actualResolver.ReadCommonEventBufferFormatForTp(ic, actualToken, tp, start);

            byte? wanted = scenario == "valid" ? format : null;
            Assert.Equal(wanted, expected);
            Assert.Equal(expected, actual);
        }
    }

    private static void MutateEventBufferConsensusInput(string scenario, byte[] tp, CompositionHostServices v2,
        CompositionHostServices current, ref ResolutionToken expectedToken, ref ResolutionToken actualToken)
    {
        switch (scenario)
        {
            case "missing-marker":
                tp.AsSpan(0x36FFC, 4).Clear();
                break;
            case "foreign-token":
                expectedToken = new ResolutionToken("foreign-publication");
                actualToken = expectedToken;
                break;
            case "stale-token":
                Assert.True(v2.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
                Assert.True(current.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
                break;
            default:
                break;
        }
    }
}
