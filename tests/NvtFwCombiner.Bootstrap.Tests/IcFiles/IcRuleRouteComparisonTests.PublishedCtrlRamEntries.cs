// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Covers preserve-version CtrlRAM public entries without retired Replace experiences.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates every formal Standard and AB CtrlRAM route using its first declared witness.</summary>
    public static TheoryData<string> PublishedCtrlRamRoutes()
    {
        TheoryData<string> rows = [];
        foreach (CanonicalFormalRouteRuntimeFixture fixture in CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(static item => item.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace))
        {
            rows.Add(fixture.RouteId);
        }
        Assert.Equal(54, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Every formal CtrlRAM route retains V2 outputs and reports through public Preview and Build entries.</summary>
        [Theory]
        [MemberData(nameof(PublishedCtrlRamRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task PublishedCtrlRamRouteEntriesMatchV2Async(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("published-ctrlram-entries");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            CanonicalFormalRouteRuntimeCase witness = Comparison.PublishedFormalWitness(routeId, 0, workspace, v2);
            string ic = witness.Fixture.Policy.Identity.IcId;
            string number = Assert.IsType<string>(witness.SelectionToken);
            Dictionary<string, byte[]> inputs = witness.Fixture.Policy.Identity.IcCountVariant == "2-8-ic"
                ? Comparison.Products.FindBankDefinition(routeId) is not null
                    ? await Comparison.SyntheticAbCtrlRamHostInputsAsync(ic, 2, workspace)
                    : Comparison.SyntheticPerfectCascadeInputs(witness.Fixture.Policy.Identity, 2)
                : witness.ExpectedMapId == "nt51932-ctrlram-fw1x-single-full-flash"
                    ? Comparison.SyntheticPerfectCascadeInputs(Assert.Single(Comparison.Products.Policy.Routes, static route =>
                        route.Identity.IcId == "NT51929" &&
                        route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                        route.Identity.MapVariant == "nt51929-ctrlram-fw200-single-full-flash").Identity, 1)
                    : witness.SlotPaths.ToDictionary(static pair => pair.Key,
                        static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            if (witness.Fixture.Policy.Identity.IcCountVariant == "2-8-ic" ||
                witness.ExpectedMapId == "nt51932-ctrlram-fw1x-single-full-flash")
            {
                Comparison.CapturedOutput.WriteLine($"{routeId} | synthetic inputs; not Golden | requested IC={ic}");
            }

            _ = await Comparison.AssertPublishedCtrlRamEntriesAsync(v2, current, ic, number, routeId,
                witness.ExpectedMapId, paths, inputs, workspace);
        }

        /// <summary>Synthetic NT51925 witnesses cover both firmware versions, topologies and reference capacities.</summary>
        [Theory]
        [InlineData(1, 0x30000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw141-single-tp-work-192k")]
        [InlineData(1, 0x40000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw141-single-full-flash-256k")]
        [InlineData(1, 0x30000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw141-cascade-tp-work-192k")]
        [InlineData(1, 0x40000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw141-cascade-full-flash-256k")]
        [InlineData(2, 0x30000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw200-single-tp-work-192k")]
        [InlineData(2, 0x40000, IcNumberSelectionTokens.SingleChip, 1, "nt51925-ctrlram-fw200-single-full-flash-256k")]
        [InlineData(2, 0x30000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw200-cascade-tp-work-192k")]
        [InlineData(2, 0x40000, IcNumberSelectionTokens.Cascade, 2, "nt51925-ctrlram-fw200-cascade-full-flash-256k")]
        public async Task PublishedNt51925CtrlRamEntriesMatchV2Async(
            byte major, int capacity, string number, byte count, string mapId)
        {
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(mapId);
            using TempWorkspace workspace = TempWorkspace.Create("published-ctrlram-synthetic");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            FirmwareImageMap map = Nt51925SingleIcSyntheticBuildTests.GetMap(major, capacity, number);
            Assert.Equal(mapId, map.MapId);
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = Nt51925SingleIcSyntheticBuildTests.CreateReference(map, major, count),
                ["replace-ctrlram-vn"] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x120, 0x5A),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            string routeId = Assert.Single(Comparison.Products.Policy.Routes, route =>
                route.Identity.IcId == "NT51925" && route.Identity.MapVariant == mapId).Identity.RouteId;
            Comparison.CapturedOutput.WriteLine($"{routeId} | synthetic reference and replacement; not Golden | count={count}");

            (CompiledComposition expected, CompiledComposition actual) = await Comparison.AssertPublishedCtrlRamEntriesAsync(
                v2, current, "NT51925", number, routeId, mapId, paths, inputs, workspace);
            // AssertPublishedSessionIdentity checks the V2 resolved map and the current physical context.
            Assert.Equal(mapId, actual.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Equal(map.CapacityBytes, expected.Plan.OutputInitialization.Capacity);
            Assert.Equal(map.CapacityBytes, actual.Plan.OutputInitialization.Capacity);
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));

            using TempWorkspace hostWorkspace = TempWorkspace.Create("nt51925-direct-host");
            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51925", number, inputs, null, hostWorkspace);
        }
    }

    private async Task<(CompiledComposition Expected, CompiledComposition Actual)> AssertPublishedCtrlRamEntriesAsync(
        CompositionHostServices v2, CompositionHostServices current, string ic, string number,
        string routeId, string mapId, Dictionary<string, string> paths,
        Dictionary<string, byte[]> inputs, TempWorkspace workspace)
    {
        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs);
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs);
        Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
        Assert.True(actual.Succeeded, CompositionExecutionTestSupport.FormatIssues(actual.Issues));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
        ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.AcceptedSession);
        ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.AcceptedSession);
        AssertPublishedSessionIdentity(routeId, mapId, expectedSession, actualSession);
        CapabilityActionReadinessSnapshot expectedReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await v2.CtrlRamAuthoring.GetActionReadinessAsync(ic, number, paths, expectedSession, TestContext.Current.CancellationToken));
        CapabilityActionReadinessSnapshot actualReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await current.CtrlRamAuthoring.GetActionReadinessAsync(ic, number, paths, actualSession, TestContext.Current.CancellationToken));

        await AssertPublishedEntriesEqualAsync(v2, expectedSession, current, actualSession, paths,
            CtrlRamVersionCliInputs(ic, number, paths), workspace, expectedReadiness, actualReadiness);
        return (expectedSession.ExactCapability!.CompiledComposition, actualSession.ExactCapability!.CompiledComposition);
    }
}
