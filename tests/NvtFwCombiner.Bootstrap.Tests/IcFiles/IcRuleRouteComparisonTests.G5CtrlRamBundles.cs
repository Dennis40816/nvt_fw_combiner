// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures CtrlRAM bundle delivery without editing firmware versions; witnesses are not Golden.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets both folder intents for the Standard CtrlRAM routes in the formal witness catalog.</summary>
    public static TheoryData<string, bool> G5FormalCtrlRamBundleCases()
    {
        HashSet<string> standardRoutes = [.. CtrlRamV2RouteRegistry.All
            .SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)
            .Select(static definition => definition.Identity.RouteId)];
        TheoryData<string, bool> rows = [];
        foreach (CanonicalFormalRouteRuntimeFixture fixture in CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(fixture => standardRoutes.Contains(fixture.RouteId) && !G5HasV2WriteRangeRefusal(fixture)))
        {
            rows.Add(fixture.RouteId, false);
            rows.Add(fixture.RouteId, true);
        }
        Assert.Equal(86, rows.Count);
        return rows;
    }

    private static bool G5HasV2WriteRangeRefusal(CanonicalFormalRouteRuntimeFixture fixture)
    {
        return fixture.Policy.Identity.MapVariant == "nt51932-ctrlram-fw1x-single-full-flash";
    }

    /// <summary>Retains both delivery intents for the formal witness refused by V2's write-range audit.</summary>
    public static TheoryData<string, bool> G5FormalCtrlRamWriteRangeRefusalCases()
    {
        CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
            G5HasV2WriteRangeRefusal);
        TheoryData<string, bool> rows = [];
        rows.Add(fixture.RouteId, false);
        rows.Add(fixture.RouteId, true);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>The NT51932 FW1x witness must retain V2's complete refusal and deliver no output.</summary>
        [Theory]
        [MemberData(nameof(G5FormalCtrlRamWriteRangeRefusalCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5FormalCtrlRamWriteRangeRefusalsMatchV2Async(string routeId, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("g5-ctrlram-write-range-refusal");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                candidate => candidate.RouteId == routeId);
            CanonicalFormalRouteRuntimeCase witness = CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2)[0];
            Dictionary<string, byte[]> inputs = witness.SlotPaths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            Dictionary<string, string> paths = witness.SlotPaths.ToDictionary(static pair => pair.Key,
                static pair => pair.Value, StringComparer.Ordinal);
            string[] naming = automatic ? [] : ["--bundle-name", "delivery"];
            string reportPath = workspace.PathFor("refused.json");
            string parent = workspace.PathFor("delivery-parent");
            _ = Directory.CreateDirectory(parent);
            string[] arguments = ["build", .. CtrlRamVersionCliInputs(fixture.Policy.Identity.IcId,
                Assert.IsType<string>(witness.SelectionToken), paths),
                "--bundle-parent", parent, "--report", reportPath, .. naming];

            CliChoiceRecordingExecution expectedExecution = new(v2.CompositionExecution);
            CliChoiceRecordingExecution actualExecution = new(current.CompositionExecution);
            CliRunResult expected = await CliTestHarness.RunReplaceAsync(v2, arguments, TestContext.Current.CancellationToken, expectedExecution);
            JsonObject expectedReport = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
            CliRunResult actual = await CliTestHarness.RunReplaceAsync(current, arguments, TestContext.Current.CancellationToken, actualExecution);
            JsonObject actualReport = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();

            Assert.Equal(1, expected.ExitCode);
            Assert.Contains("external-tool.write-range.violation", expected.Error, StringComparison.Ordinal);
            Assert.Equal(expected, actual);
            Comparison.AssertReportProjectionEqual(expectedReport, actualReport,
                Assert.IsType<ResolvedCapability>(Assert.Single(expectedExecution.Requests).AcceptedSession.ExactCapability),
                Assert.IsType<ResolvedCapability>(Assert.Single(actualExecution.Requests).AcceptedSession.ExactCapability));
            Assert.Null(expectedReport["BundleDelivery"]);
            Assert.Null(actualReport["BundleDelivery"]);
            Assert.Empty(Directory.EnumerateFileSystemEntries(parent));
            Assert.All(witness.SlotPaths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }

        /// <summary>Each formal route retains all V2 delivered names, bytes and receipt fields under both folder intents.</summary>
        [Theory]
        [MemberData(nameof(G5FormalCtrlRamBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5FormalCtrlRamBundlesMatchV2Async(string routeId, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("g5-formal-ctrlram-bundle");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                candidate => candidate.RouteId == routeId);
            CanonicalFormalRouteRuntimeCase witness = CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2)[0];
            string number = Assert.IsType<string>(witness.SelectionToken);
            Dictionary<string, byte[]> inputs = fixture.Policy.Identity.IcCountVariant == "2-8-ic"
                ? Comparison.SyntheticPerfectCascadeInputs(fixture.Policy.Identity.IcId, 2)
                : witness.SlotPaths.ToDictionary(static pair => pair.Key,
                    static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            ActiveSessionSnapshot session = PrepareCtrlRamHost(v2, fixture.Policy.Identity.IcId, number, paths, inputs, null);
            Assert.Equal(fixture.Policy.Identity, Assert.IsType<ResolvedCapability>(session.ExactCapability).Identity);
            Comparison.CapturedOutput.WriteLine($"canonical-derived/synthetic, not Golden | {routeId} | preserve version | automatic={automatic}");

            JsonObject report = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.CtrlRamReplace,
                CtrlRamVersionCliInputs(fixture.Policy.Identity.IcId, number, paths), automatic);

            Assert.Equal(witness.ExpectedMapId, report["MapId"]!.GetValue<string>());
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }

    /// <summary>Gets all eight NT51925 Standard CtrlRAM maps with automatic and edited folder delivery.</summary>
    public static TheoryData<byte, int, string, byte, bool> G5Nt51925CtrlRamBundleCases()
    {
        TheoryData<byte, int, string, byte, bool> rows = [];
        byte[] majors = [1, 2];
        int[] capacities = [0x30000, 0x40000];
        foreach (byte major in majors)
        {
            foreach (int capacity in capacities)
            {
                rows.Add(major, capacity, IcNumberSelectionTokens.SingleChip, 1, false);
                rows.Add(major, capacity, IcNumberSelectionTokens.SingleChip, 1, true);
                rows.Add(major, capacity, IcNumberSelectionTokens.Cascade, 2, false);
                rows.Add(major, capacity, IcNumberSelectionTokens.Cascade, 2, true);
            }
        }
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>Synthetic NT51925 references retain the complete V2 bundle, including the locked output name.</summary>
        [Theory]
        [MemberData(nameof(G5Nt51925CtrlRamBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5Nt51925CtrlRamBundlesMatchV2Async(byte major, int capacity, string number, byte count, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(number);
            using TempWorkspace workspace = TempWorkspace.Create("g5-nt51925-ctrlram-bundle");
            FirmwareImageMap map = Nt51925SingleIcSyntheticBuildTests.GetMap(major, capacity, number);
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = Nt51925SingleIcSyntheticBuildTests.CreateReference(map, major, count),
                ["replace-ctrlram-vn"] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x120, 0x5A),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | {map.MapId} | preserve version | automatic={automatic}");

            JsonObject report = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.CtrlRamReplace,
                CtrlRamVersionCliInputs("NT51925", number, paths), automatic);

            Assert.Equal(map.MapId, report["MapId"]!.GetValue<string>());
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }

    /// <summary>Reuses every admitted AB count and A, B or Both, adding the two bundle folder intents.</summary>
    public static TheoryData<string, int, AbCtrlRamBankSelection, bool> G5PreservedBankBundleCases()
    {
        TheoryData<string, int, AbCtrlRamBankSelection, bool> rows = [];
        foreach (TheoryDataRow<string, int, AbCtrlRamBankSelection> row in SyntheticAbCtrlRamHostCounts())
        {
            (string ic, int count, AbCtrlRamBankSelection banks) = row.Data;
            rows.Add(ic, count, banks, false);
            rows.Add(ic, count, banks, true);
        }
        Assert.Equal(168, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>Bank Replace delivers identical V2 bundles with versions preserved and no version-edit arguments.</summary>
        [Theory]
        [MemberData(nameof(G5PreservedBankBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5PreservedBankBundlesMatchV2Async(string ic, int count, AbCtrlRamBankSelection banks, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("g5-preserved-bank-bundle");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(ic, count, workspace);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            string[] options = [.. CtrlRamVersionCliInputs(ic, SyntheticAbIcNumber(ic, count), paths),
                "--bank", banks.ToString().ToLowerInvariant()];
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | {ic}/{count}/{banks} | preserve version | automatic={automatic}");

            _ = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.CtrlRamReplace, options, automatic);

            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }

        /// <summary>The three existing main-BIN-only CLI version witnesses now compare complete bundles on both hosts.</summary>
        [Theory]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x40000, false)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x40000, true)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x3C000, false)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x3C000, true)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000, false)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000, true)]
        public async Task G5StandardVersionBundlesMatchV2Async(string ic, string caseId, int length, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("g5-standard-version-bundle");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, length);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            string[] options = [.. CtrlRamVersionCliInputs(ic, IcNumberSelectionTokens.SingleChip, paths),
                "--firmware-version", "27", "--firmware-sub-version", "04"];
            Comparison.CapturedOutput.WriteLine($"canonical-derived, not Golden | {ic}/{length:X} | paired version edit | automatic={automatic}");

            _ = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.CtrlRamReplace, options, automatic);

            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }
}
