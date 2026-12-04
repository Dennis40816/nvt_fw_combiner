// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the remaining retained workflows through complete public-host deliveries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets both representative ICs for every retained non-AB delivery workflow.</summary>
    public static TheoryData<string, string> RemainingDeliveredBundleRoutes()
    {
        TheoryData<string, string> routes = [];
        routes.Add(ExperienceIds.StandardMerge, "NT51950");
        routes.Add(ExperienceIds.StandardMerge, "NT51929");
        routes.Add(ExperienceIds.GeneralMerge, "NT51950");
        routes.Add(ExperienceIds.GeneralMerge, "NT51929");
        routes.Add(ExperienceIds.CtrlRamReplace, "NT51950");
        routes.Add(ExperienceIds.CtrlRamReplace, "NT51929");
        return routes;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Edited folder names retain every V2 file, complete receipt and report after an occupied-folder collision.</summary>
        [Theory]
        [MemberData(nameof(RemainingDeliveredBundleRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task RemainingDeliveredBundlesMatchV2Async(string workflow, string ic)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("remaining-delivery-parity");
            string[] options = RemainingDeliveryArguments(workspace, workflow, ic);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            (JsonObject expected, ResolvedCapability expectedPublication) = await BuildWorkflowDeliveryAsync(v2, workspace, "v2", workflow, options);
            (JsonObject actual, ResolvedCapability actualPublication) = await BuildWorkflowDeliveryAsync(current, workspace, "ic", workflow, options);

            DeliveredReportComparison.AssertEqual(DeliveredReportComparison.NormalizeDeliveredReport(expected, expectedPublication),
                DeliveredReportComparison.NormalizeDeliveredReport(actual, actualPublication), "Report");
            AssertDeliveredBundlesEqual(expected, actual);
        }

        /// <summary>Automatic folder and file names, including repeat-delivery suffixes, retain complete V2 bundles.</summary>
        [Theory]
        [MemberData(nameof(RemainingDeliveredBundleRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task RemainingAutomaticDeliveredBundleNamesMatchV2Async(string workflow, string ic)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("remaining-automatic-delivery-parity");
            string[] options = RemainingDeliveryArguments(workspace, workflow, ic);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            (JsonObject expected, ResolvedCapability expectedPublication) = await BuildAutomaticWorkflowDeliveryAsync(v2, workspace, "v2", workflow, options);
            (JsonObject actual, ResolvedCapability actualPublication) = await BuildAutomaticWorkflowDeliveryAsync(current, workspace, "ic", workflow, options);

            Assert.Equal(Path.GetFileName(expected["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()),
                Path.GetFileName(actual["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()));
            DeliveredReportComparison.AssertEqual(DeliveredReportComparison.NormalizeDeliveredReport(expected, expectedPublication),
                DeliveredReportComparison.NormalizeDeliveredReport(actual, actualPublication), "Report");
            AssertDeliveredBundlesEqual(expected, actual);
        }

        /// <summary>An existing file cannot become a bundle parent on either source, and refusal writes no artifacts.</summary>
        [Theory]
        [MemberData(nameof(RemainingDeliveredBundleRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task RemainingDeliveredBundleExistingDestinationRefusalsMatchV2Async(string workflow, string ic)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("remaining-delivery-refusal-parity");
            string[] options = RemainingDeliveryArguments(workspace, workflow, ic);
            string occupied = workspace.Write("occupied.bin", [0x37]);
            string report = workspace.PathFor("refused.json");
            string[] entries = [.. Directory.EnumerateFileSystemEntries(workspace.Root, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)];
            string[] arguments = ["build", .. options, "--bundle-parent", occupied, "--report", report];
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CliRunResult expected = await CliTestHarness.RunAsync(v2, workflow, arguments, TestContext.Current.CancellationToken);
            CliRunResult actual = await CliTestHarness.RunAsync(current, workflow, arguments, TestContext.Current.CancellationToken);

            Assert.Equal(64, expected.ExitCode);
            Assert.Contains(CompositionOutputBundleValidationIssueCodes.ParentInvalid, expected.Error, StringComparison.Ordinal);
            Assert.Equal(expected, actual);
            Assert.Equal<byte>([0x37], File.ReadAllBytes(occupied));
            Assert.False(File.Exists(report));
            Assert.Equal(entries, Directory.EnumerateFileSystemEntries(workspace.Root, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal));
        }
    }

    private static string[] RemainingDeliveryArguments(TempWorkspace workspace, string workflow, string ic)
    {
        switch (workflow)
        {
            case ExperienceIds.StandardMerge:
                JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(ic[2..]);
                Dictionary<string, byte[]> standardInputs = V2StandardMergeGoldenTestSupport.ReadInputs(golden.GetProperty("inputs"));
                Dictionary<string, string> standardPaths = CompositionExecutionTestSupport.WriteInputFiles(workspace, standardInputs);
                return ["--profile", ic, "--dp", standardPaths[CompositionAddressSpaceIds.DpInput],
                    "--tp", standardPaths[CompositionAddressSpaceIds.TpInput]];
            case ExperienceIds.GeneralMerge:
                string first = workspace.Write("first/source.bin", [0x10, 0x11]);
                string second = workspace.Write("second/source.bin", [0x21, 0x22]);
                return ["--profile", ic, "--size", "0x8", "--mapping", $"0x0+0x1+0x2={first}",
                    "--mapping", $"0x0+0x5+0x2={second}"];
            case ExperienceIds.CtrlRamReplace:
                string caseId = ic switch
                {
                    "NT51950" => "nt51950-fw200-single-auto-prj-676-20260717",
                    "NT51929" => "nt51929-fw200-single-auto-prj-594-20260717",
                    _ => throw new ArgumentOutOfRangeException(nameof(ic)),
                };
                Dictionary<string, byte[]> ctrlRamInputs = CtrlRamHostInputs(caseId, 0x40000);
                Dictionary<string, string> ctrlRamPaths = CompositionExecutionTestSupport.WriteInputFiles(workspace, ctrlRamInputs);
                string[] replacements = [.. ctrlRamPaths.Where(static pair => pair.Key != CompositionSlotIds.ReplaceBase)
                    .SelectMany<KeyValuePair<string, string>, string>(static pair => ["--ctrlram", $"{pair.Key}={pair.Value}"])];
                return ["--profile", ic, "--ic-num", IcNumberSelectionTokens.SingleChip,
                    "--base", ctrlRamPaths[CompositionSlotIds.ReplaceBase], .. replacements];
            default:
                throw new ArgumentOutOfRangeException(nameof(workflow));
        }
    }

    private static Task<(JsonObject Report, ResolvedCapability Publication)> BuildDeliveryAsync(CompositionHostServices host, TempWorkspace workspace,
        string side, string ic, string? topology, string a, string b, bool includeA)
    {
        return BuildWorkflowDeliveryAsync(host, workspace, side, ExperienceIds.AbMerge,
            DeliveryArguments(ic, topology, a, b, includeA));
    }

    private static Task<(JsonObject Report, ResolvedCapability Publication)> BuildAutomaticDeliveryAsync(CompositionHostServices host, TempWorkspace workspace,
        string side, string ic, string? topology, string tp, bool includeA)
    {
        return BuildAutomaticWorkflowDeliveryAsync(host, workspace, side, ExperienceIds.AbMerge,
            DeliveryArguments(ic, topology, tp, tp, includeA));
    }
}
