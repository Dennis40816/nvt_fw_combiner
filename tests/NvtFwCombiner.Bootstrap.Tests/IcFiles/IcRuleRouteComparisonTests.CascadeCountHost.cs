// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Host count cases require the separately reviewed CtrlRAM definition pins.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>The declared NT51925 interval and FW1 zero behavior retain full V2 output parity.</summary>
        [Theory]
        [InlineData(1, 2, 0x30000)]
        [InlineData(1, 3, 0x30000)]
        [InlineData(1, 3, 0x40000)]
        [InlineData(2, 2, 0x30000)]
        [InlineData(2, 3, 0x30000)]
        [InlineData(2, 3, 0x40000)]
        [InlineData(1, 0, 0x30000)]
        public async Task CascadeCountNt51925HostMatchesV2(byte major, byte count, int capacity)
        {
            using TempWorkspace workspace = TempWorkspace.Create("cascade-count-host");
            Dictionary<string, byte[]> inputs = Nt51925CascadeInputs(major, count, capacity);

            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51925", "cascade", inputs, null, workspace);
        }

        /// <summary>FW2 zero retains the complete V2 host refusal.</summary>
        [Fact]
        public async Task CascadeCountNt51925HostRefusalMatchesV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("cascade-count-refusal");
            Dictionary<string, byte[]> inputs = Nt51925CascadeInputs(2, 0);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51925", "cascade", paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51925", "cascade", paths, inputs);

            Assert.False(expected.Succeeded);
            Assert.NotEmpty(expected.Issues);
            Assert.False(actual.Succeeded);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Issues"));
        }

        /// <summary>NT51926 zero still selects V2's requested cascade minimum instead of count zero.</summary>
        [Fact]
        public async Task CascadeCountNt51926ZeroHostMatchesV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("cascade-count-zero");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-cascade3-auto-prj-597-20260718", 0x40000);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot baseline = PrepareCtrlRamHost(v2, "NT51926", "cascade", paths, inputs, null);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(baseline.ExactCapability);
            byte[] reference = inputs[CompositionSlotIds.ReplaceBase];
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference,
                capability.CompiledComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution,
                out FirmwareConfigMetadata metadata, out _));
            reference[checked((int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 0;

            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51926", "cascade", inputs, null, workspace);
        }
    }

    private static Dictionary<string, byte[]> Nt51925CascadeInputs(byte major, byte count, int capacity = 0x30000)
    {
        FirmwareImageMap map = Nt51925SingleIcSyntheticBuildTests.GetMap(major, capacity, "cascade");
        byte[] replacement = new byte[0x120];
        replacement[0] = 0x5A;
        return new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = Nt51925SingleIcSyntheticBuildTests.CreateReference(map, major, count),
            ["replace-ctrlram-vn"] = replacement,
        };
    }
}
