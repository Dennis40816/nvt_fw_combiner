// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Uses the existing NT51925 synthetic owners for metadata and naming, without Golden claims.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets both Standard firmware versions and every CtrlRAM version, capacity and topology combination.</summary>
    public static TheoryData<string, byte, int, string, byte> MetadataNamingNt51925Cases()
    {
        TheoryData<string, byte, int, string, byte> cases = [];
        byte[] versions = [1, 2];
        int[] capacities = [0x30000, 0x40000];
        foreach (byte major in versions)
        {
            foreach (int capacity in capacities)
            {
                cases.Add(ExperienceIds.CtrlRamReplace, major, capacity, IcNumberSelectionTokens.SingleChip, 1);
                cases.Add(ExperienceIds.CtrlRamReplace, major, capacity, IcNumberSelectionTokens.Cascade, 2);
            }
            cases.Add(ExperienceIds.StandardMerge, major, 0x40000, "selector-free", 1);
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>All synthetic NT51925 routes compare the entire public firmware batch with actual captured files.</summary>
        [Theory]
        [MemberData(nameof(MetadataNamingNt51925Cases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task MetadataBatchNt51925PublicHostsMatchV2Async(string workflow, byte major, int capacity, string number, byte count)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(number);
            using TempWorkspace workspace = TempWorkspace.Create("metadata-batch-nt51925");
            Dictionary<string, string> paths = Nt51925MetadataNamingPaths(workspace, workflow, major, capacity, number, count);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            ActiveSessionSnapshot left = await PrepareMetadataNamingSessionAsync(v2, workflow, "NT51925", number, paths);
            ActiveSessionSnapshot right = await PrepareMetadataNamingSessionAsync(current, workflow, "NT51925", number, paths);
            FirmwareInspectionSnapshotInput[] inputs = MetadataBatchInputs(workflow, paths, left, null);
            FirmwareInspectionSnapshotInput[] candidate = [.. inputs.Select(input => input with { ExactCapability = right.ExactCapability })];
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | NT51925/{workflow}/{major}/{capacity}/{number}/{count}");

            FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                "NT51925", inputs, TestContext.Current.CancellationToken);
            FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                "NT51925", candidate, TestContext.Current.CancellationToken);

            Assert.Contains(expected.InspectionsById.Values, static snapshot => snapshot.FirmwareConfig is { IsFirmwareVersionBarValid: true });
            Assert.Contains(expected.InspectionsById.Values, static snapshot => snapshot.InputSlotStatus is { IsTerminal: true, BlocksBuild: false });
            Comparison.AssertMetadataBatchUsingExistingOwner(expected, actual, v2, current);
        }

        /// <summary>Both firmware intervals and all synthetic CtrlRAM maps compare public naming and complete Build results.</summary>
        [Theory]
        [MemberData(nameof(MetadataNamingNt51925Cases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task NamingProposalNt51925PublicHostsMatchV2Async(string workflow, byte major, int capacity, string number, byte count)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(number);
            using TempWorkspace workspace = TempWorkspace.Create("naming-proposal-nt51925");
            Dictionary<string, string> paths = Nt51925MetadataNamingPaths(workspace, workflow, major, capacity, number, count);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            ActiveSessionSnapshot expected = await PrepareMetadataNamingSessionAsync(v2, workflow, "NT51925", number, paths);
            ActiveSessionSnapshot actual = await PrepareMetadataNamingSessionAsync(current, workflow, "NT51925", number, paths);
            CapabilityActionReadinessSnapshot? expectedReadiness = await MetadataNamingReadinessAsync(v2, expected, number, paths);
            CapabilityActionReadinessSnapshot? actualReadiness = await MetadataNamingReadinessAsync(current, actual, number, paths);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | NT51925/{workflow}/{major}/{capacity}/{number}/{count}");

            await Comparison.CompareNamingProposalAndBuildAsync(v2, expected, current, actual, paths, workspace, expectedReadiness, actualReadiness);
        }
    }

    private static Dictionary<string, string> Nt51925MetadataNamingPaths(TempWorkspace workspace, string workflow,
        byte major, int capacity, string number, byte count)
    {
        Dictionary<string, byte[]> bytes = workflow == ExperienceIds.CtrlRamReplace
            ? new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = Nt51925SingleIcSyntheticBuildTests.CreateReference(
                    Nt51925SingleIcSyntheticBuildTests.GetMap(major, capacity, number), major, count),
                ["replace-ctrlram-vn"] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x120, 0x5A),
            }
            : new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpInput] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(capacity, 0x37),
                // The TP input needs a readable version bar and chip count, so it reuses the single chip reference.
                [CompositionAddressSpaceIds.TpInput] = Nt51925SingleIcSyntheticBuildTests.CreateReference(
                    Nt51925SingleIcSyntheticBuildTests.GetMap(major, 0x30000, IcNumberSelectionTokens.SingleChip), major, count),
            };
        return CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
    }
}
