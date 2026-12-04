// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Completes synthetic NT51925 route coverage without claiming Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Every CtrlRAM capacity, version and topology must select its route and retain complete V2 output parity.</summary>
        [Theory]
        [InlineData(1, 0x30000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw141-single-tp-work-192k")]
        [InlineData(2, 0x30000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw200-single-tp-work-192k")]
        [InlineData(1, 0x40000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw141-single-full-flash-256k")]
        [InlineData(2, 0x40000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw200-single-full-flash-256k")]
        [InlineData(1, 0x30000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw141-cascade-tp-work-192k")]
        [InlineData(2, 0x30000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw200-cascade-tp-work-192k")]
        [InlineData(1, 0x40000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw141-cascade-full-flash-256k")]
        [InlineData(2, 0x40000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw200-cascade-full-flash-256k")]
        public async Task Nt51925SyntheticCtrlRamRouteMatrixMatchesV2(
            byte major, int capacity, string number, byte count, string mapId)
        {
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(mapId);
            using TempWorkspace workspace = TempWorkspace.Create("nt51925-synthetic-matrix");
            FirmwareImageMap map = Nt51925SingleIcSyntheticBuildTests.GetMap(major, capacity, number);
            Assert.Equal(mapId, map.MapId);
            string routeId = Assert.Single(Comparison.Products.Policy.Routes, route =>
                route.Identity.IcId == "NT51925" && route.Identity.MapVariant == mapId).Identity.RouteId;
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = Nt51925SingleIcSyntheticBuildTests.CreateReference(map, major, count),
                ["replace-ctrlram-vn"] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x120, 0x5A),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51925", number, paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51925", number, paths, inputs);

            Comparison.CapturedOutput.WriteLine($"synthetic; not Golden | {routeId} | reference={capacity} | chip-count={count}");
            Comparison.CapturedOutput.WriteLine($"V2 preparation: {expected.Succeeded}; {CompositionExecutionTestSupport.FormatIssues(expected.Issues)}");
            Comparison.CapturedOutput.WriteLine($"IC preparation: {actual.Succeeded}; {CompositionExecutionTestSupport.FormatIssues(actual.Issues)}");
            Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            Assert.True(actual.Succeeded, CompositionExecutionTestSupport.FormatIssues(actual.Issues));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
            ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.AcceptedSession);
            ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.AcceptedSession);
            ResolvedCapability expectedCapability = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
            ResolvedCapability actualCapability = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
            Assert.Equal(routeId, expectedCapability.Identity.RouteId);
            Assert.Equal(routeId, actualCapability.Identity.RouteId);
            Assert.Equal(mapId, expectedCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Equal(mapId, actualCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Equal(map.CapacityBytes, expectedCapability.CompiledComposition.Plan.OutputInitialization.Capacity);
            Assert.Equal(map.CapacityBytes, actualCapability.CompiledComposition.Plan.OutputInitialization.Capacity);

            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51925", number, inputs, null, workspace);
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }
}
