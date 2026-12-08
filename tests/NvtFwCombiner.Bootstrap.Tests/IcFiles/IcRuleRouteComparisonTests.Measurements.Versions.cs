// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures every declared Common FW interval boundary at the public host.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates the byte-version predecessor, boundary and successor of all postbuild intervals.</summary>
    public static TheoryData<string, byte, byte, byte> MeasurementCommonFwBoundaries()
    {
        TheoryData<string, byte, byte, byte> rows = [];
        int[] deltas = [-1, 0, 1];
        foreach (LegacyCombinerPostbuildProfile profile in BuiltInPostbuildProfileCatalog.All)
        {
            LegacyCombinerCommonFwVersion version = profile.EffectiveCommonFwVersion;
            int boundary = (version.Major << 16) | (version.Minor << 8) | version.Additional;
            foreach (int delta in deltas)
            {
                int sample = boundary + delta;
                rows.Add(profile.IcId, checked((byte)(sample >> 16)),
                    checked((byte)((sample >> 8) & 0xFF)), checked((byte)(sample & 0xFF)));
            }
        }
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Every interval sample compares complete output bytes or the complete V2 host refusal.</summary>
        [Theory]
        [MemberData(nameof(MeasurementCommonFwBoundaries), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task MeasurementCommonFwIntervalHostsMatchV2(string ic, byte major, byte minor, byte additional)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("measure-common-fw-boundary");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs(ic, major, minor, additional, v2);
            Comparison.CapturedOutput.WriteLine($"synthetic: canonical-derived reference with Common FW {major}.{minor}.{additional}; not Golden");

            _ = await Comparison.AssertMeasuredCtrlRamOutcomeAsync(ic, "single", inputs, workspace);
        }

        /// <summary>Missing canonical version metadata compares the complete public host refusal.</summary>
        [Theory]
        [InlineData("NT51925")]
        [InlineData("NT51926")]
        public async Task MeasurementCommonFwMissingMetadataHostsMatchV2(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("measure-common-fw-missing");
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs(ic, 2, 0, 0, await Comparison.CtrlRamHostAsync(false));
            byte[] reference = inputs[CompositionSlotIds.ReplaceBase];
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata));
            reference.AsSpan(checked((int)metadata.StructureStart + 0xFFC), 4).Clear();
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs);
            Assert.False(expected.Succeeded);

            _ = await Comparison.AssertMeasuredCtrlRamOutcomeAsync(ic, "single", inputs, workspace);
        }
    }

    private Dictionary<string, byte[]> MeasurementVersionInputs(
        string ic, byte major, byte minor, byte additional, CompositionHostServices v2, int count = 1)
    {
        bool splitVersion = ic is "NT51925" or "NT51926";
        string interval = major >= 2 ? "fw200" : "fw141";
        CapabilityRouteIdentity identity = Assert.Single(products.Policy.Routes, route =>
            route.Identity.IcId == ic && route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
            route.Identity.IcCountVariant == (count == 1 ? "1-ic" : "2-8-ic") &&
            route.Identity.MapVariant.Contains("full-flash", StringComparison.Ordinal) &&
            !route.Identity.MapVariant.Contains("-ab-merge-", StringComparison.Ordinal) &&
            (!splitVersion || route.Identity.MapVariant.Contains(interval, StringComparison.Ordinal))).Identity;
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        byte[] reference = count > 1 || ic == "NT51932" ? SyntheticPerfectCascadeInputs(identity, count)[CompositionSlotIds.ReplaceBase] : ic == "NT51925"
            ? Nt51925SingleIcSyntheticBuildTests.CreateReference(definition.Map, major >= 2 ? (byte)2 : (byte)1, 1)
            : CanonicalFormalRouteRuntimeFixtureCatalog.ReadCtrlRamCanonicalBase(identity, 1).Bytes;
        CanonicalFormalRouteRuntimeFixtureCatalog.PlaceFirmwareConfigBackupForTopology(reference, identity, checked((byte)count));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata));
        FirmwareRegion primary = Assert.Single(definition.Map.Regions, static region => region.RegionId == "fw-config-source");
        ReplaceInputSlot replacement = v2.CtrlRamAuthoring.GetDiscoveryDisplayFromAcceptedBase(ic,
            count == 1 ? "single" : IcNumberSelectionTokens.CascadeTwoToEight, reference).InputSlots[0];
        byte[] version = [major, minor, additional];
        version.CopyTo(reference.AsSpan(checked((int)metadata.StructureStart + FirmwareConfigLayout.CommonFwMajorVersionOffset)));
        version.CopyTo(reference.AsSpan(checked((int)primary.Range.Start + FirmwareConfigLayout.CommonFwMajorVersionOffset)));
        return new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            [replacement.SlotId] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x100000, 0x51),
        };
    }

    private async Task<CtrlRamAuthoringSessionPreparation> AssertMeasuredCtrlRamOutcomeAsync(string ic, string number, Dictionary<string, byte[]> inputs,
        TempWorkspace workspace)
    {
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs);
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs);
        output.WriteLine($"V2 preparation: {expected.Succeeded}; IC preparation: {actual.Succeeded}; " +
            $"V2: {CompositionExecutionTestSupport.FormatIssues(expected.Issues)}; IC: {CompositionExecutionTestSupport.FormatIssues(actual.Issues)}");
        Assert.Equal(expected.Succeeded, actual.Succeeded);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
        if (!expected.Succeeded)
        {
            Assert.NotEmpty(expected.Issues);
            Assert.Null(expected.AcceptedSession);
            Assert.Null(actual.AcceptedSession);
            Assert.False(File.Exists(workspace.PathFor("v2/result.bin")));
            Assert.False(File.Exists(workspace.PathFor("ic/result.bin")));
            return actual;
        }
        await AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, null, workspace);
        return actual;
    }
}
