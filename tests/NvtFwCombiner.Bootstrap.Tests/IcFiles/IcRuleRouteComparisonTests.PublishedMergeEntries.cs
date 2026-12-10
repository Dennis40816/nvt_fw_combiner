// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Covers Standard and AB Merge public Preview and Build route comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates every formal Standard route and both NT51928 capacity witnesses.</summary>
    public static TheoryData<string, int> PublishedStandardRoutes()
    {
        TheoryData<string, int> rows = [];
        foreach (CanonicalFormalRouteRuntimeFixture fixture in CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(static item => item.Policy.Identity.WorkflowId == ExperienceIds.StandardMerge))
        {
            rows.Add(fixture.RouteId, 0);
            if (fixture.Policy.Identity.IcId == "NT51928")
            {
                rows.Add(fixture.RouteId, 1);
            }
        }
        Assert.Equal(11, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Each Standard witness retains complete V2 outputs at service and CLI Preview and Build entries.</summary>
        [Theory]
        [MemberData(nameof(PublishedStandardRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task PublishedStandardRouteEntriesMatchV2Async(string routeId, int caseIndex)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("published-standard-entries");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            CanonicalFormalRouteRuntimeCase witness = Comparison.PublishedFormalWitness(routeId, caseIndex, workspace, v2);
            Dictionary<string, string> paths = new(witness.SlotPaths, StringComparer.Ordinal);
            string ic = witness.Fixture.Policy.Identity.IcId;

            await Comparison.AssertPublishedStandardEntriesAsync(v2, current, ic, routeId, witness.ExpectedMapId, paths, workspace);
        }

        /// <summary>Synthetic NT51925 TP metadata covers both maps omitted by the formal fixture catalog.</summary>
        [Theory]
        [InlineData(1, "nt51925-standard-merge-256k")]
        [InlineData(2, "nt51925-standard-merge-fw2-256k")]
        public async Task PublishedNt51925StandardEntriesMatchV2Async(byte major, string mapId)
        {
            ArgumentNullException.ThrowIfNull(mapId);
            using TempWorkspace workspace = TempWorkspace.Create("published-standard-synthetic");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpInput] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x40000, 0x37),
                [CompositionAddressSpaceIds.TpInput] = Nt51925MapClassificationTests.CreateReference(major, 0x30000),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            string routeId = Assert.Single(Comparison.Products.Policy.Routes, static route =>
                route.Identity.IcId == "NT51925" && route.Identity.WorkflowId == ExperienceIds.StandardMerge).Identity.RouteId;
            Comparison.CapturedOutput.WriteLine($"{routeId} | synthetic TP and DP; not Golden | {mapId}");

            await Comparison.AssertPublishedStandardEntriesAsync(v2, current, "NT51925", routeId, mapId, paths, workspace);
        }
    }

    private async Task AssertPublishedStandardEntriesAsync(
        CompositionHostServices v2, CompositionHostServices current, string ic, string routeId, string mapId,
        Dictionary<string, string> paths, TempWorkspace workspace)
    {
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(static pair => new CompiledAuthoringSelectedInput(
            pair.Key, pair.Value, IcRuleGoldenExecutionTests.ReadPath(pair.Value)))];
        CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);
        CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
        ActiveSessionSnapshot expectedSession = PublishedPreparedSession(expected);
        ActiveSessionSnapshot actualSession = PublishedPreparedSession(actual);
        AssertPublishedSessionIdentity(routeId, mapId, expectedSession, actualSession);
        string[] ldc = paths.TryGetValue(CompositionAddressSpaceIds.LdcInput, out string? path) ? ["--ldc", path] : [];
        string[] options = ["--profile", ic, "--dp", paths[CompositionAddressSpaceIds.DpInput],
            "--tp", paths[CompositionAddressSpaceIds.TpInput], .. ldc];

        await AssertPublishedEntriesEqualAsync(v2, expectedSession, current, actualSession, paths, options, workspace);
    }

    /// <summary>Enumerates every AB route with Normal and Dummy DP, preserving the topology witness.</summary>
    public static TheoryData<string, AbMergeDpMode> PublishedAbRoutes()
    {
        TheoryData<string, AbMergeDpMode> rows = [];
        foreach (CanonicalFormalRouteRuntimeFixture fixture in CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(static item => item.Policy.Identity.WorkflowId == ExperienceIds.AbMerge))
        {
            rows.Add(fixture.RouteId, AbMergeDpMode.Normal);
            rows.Add(fixture.RouteId, AbMergeDpMode.Dummy);
        }
        Assert.Equal(12, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Every AB route retains V2 Preview and Build bytes, names, SHA, issues and CLI reports.</summary>
        [Theory]
        [MemberData(nameof(PublishedAbRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task PublishedAbRouteEntriesMatchV2Async(string routeId, AbMergeDpMode mode)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("published-ab-entries");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            CanonicalFormalRouteRuntimeCase witness = Comparison.PublishedFormalWitness(routeId, 0, workspace, v2);
            string ic = witness.Fixture.Policy.Identity.IcId;
            Dictionary<string, string> paths = witness.SlotPaths
                .Where(pair => mode == AbMergeDpMode.Normal || pair.Key != CompositionAddressSpaceIds.DpAbInput)
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
            string? topology = ic == "NT51950"
                ? witness.Fixture.Policy.Identity.IcCountVariant == "1-ic" ? "single" : "cascade"
                : null;
            TopologySelection? requestedTopology = topology is null
                ? null
                : new TopologySelection(Assert.NotNull(witness.ExpectedFirmwareConfigChipCount), topology,
                    TopologySelectionSource.Requested, "published-route-comparison");
            CompiledAuthoringSessionPreparation expected = await AbMergeTestSupport.PrepareAsync(
                v2, ic, paths, TestContext.Current.CancellationToken, requestedTopology, mode);
            CompiledAuthoringSessionPreparation actual = await AbMergeTestSupport.PrepareAsync(
                current, ic, paths, TestContext.Current.CancellationToken, requestedTopology, mode);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
            ActiveSessionSnapshot expectedSession = PublishedPreparedSession(expected);
            ActiveSessionSnapshot actualSession = PublishedPreparedSession(actual);
            AssertPublishedSessionIdentity(routeId, witness.ExpectedMapId, expectedSession, actualSession);
            CapabilityActionReadinessSnapshot expectedReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
                await v2.AbMergeAuthoring.GetActionReadinessAsync(expectedSession, TestContext.Current.CancellationToken));
            CapabilityActionReadinessSnapshot actualReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
                await current.AbMergeAuthoring.GetActionReadinessAsync(actualSession, TestContext.Current.CancellationToken));
            string[] selection = topology is null ? [] : ["--ab-topology", topology];
            string[] dp = mode == AbMergeDpMode.Normal
                ? ["--dp-mode", "normal", "--dp-ab", paths[CompositionAddressSpaceIds.DpAbInput]]
                : ["--dp-mode", "dummy", "--acknowledge-non-tp-ff"];
            string[] options = ["--profile", ic, "--tp-a", paths[CompositionAddressSpaceIds.TpAInput],
                "--tp-b", paths[CompositionAddressSpaceIds.TpBInput], .. selection, .. dp];
            Comparison.CapturedOutput.WriteLine($"DP mode: {mode}; topology: {topology ?? "selector-free"}; Dummy DP is synthetic, not Golden");

            await Comparison.AssertPublishedEntriesEqualAsync(v2, expectedSession, current, actualSession,
                paths, options, workspace, expectedReadiness, actualReadiness);
        }
    }
}
