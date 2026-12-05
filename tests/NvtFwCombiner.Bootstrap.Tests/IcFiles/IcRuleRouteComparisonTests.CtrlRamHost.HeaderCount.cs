// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares contradictory synthetic header/FWConfig counts; these cases are not Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Selecting the FWConfig count admits authoring, then the numeric selection mode refuses Preview and Build.</summary>
        [Theory]
        [InlineData("NT51919", false)]
        [InlineData("NT51919", true)]
        [InlineData("NT51929", false)]
        [InlineData("NT51929", true)]
        [InlineData("NT51932", false)]
        [InlineData("NT51932", true)]
        public async Task CtrlRamSyntheticHeaderCountConflictWithMatchingFwConfigRetainsV2OutputRefusal(string ic, bool build)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-synthetic-header-count");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeHeaderCountConflictInputs(ic);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            ActiveSessionSnapshot expectedSession = PrepareCtrlRamHost(v2, ic, "3", paths, inputs, null);
            ActiveSessionSnapshot actualSession = PrepareCtrlRamHost(current, ic, "3", paths, inputs, null);
            ResolvedCapability expectedCapability = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
            Assert.Equal(3, expectedCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection?.ChipCount);

            // Trunk V2 retains the numeric token in the accepted plan; its cascade profile rejects that mode before execution.
            ArgumentException expected = await Assert.ThrowsAsync<ArgumentException>(
                () => ExecuteCtrlRamHostAsync(v2, expectedSession, ic, "3", paths, build,
                    workspace.PathFor("v2/contradictory.bin")));
            ArgumentException actual = await Assert.ThrowsAsync<ArgumentException>(
                () => ExecuteCtrlRamHostAsync(current, actualSession, ic, "3", paths, build,
                    workspace.PathFor("ic/contradictory.bin")));

            Assert.Equal(
                "IC number selection mode must match the compiled composition IC number policy. (Parameter 'selection')",
                expected.Message);
            Assert.Equal(expected.Message, actual.Message);
            Assert.Equal("selection", expected.ParamName);
            Assert.Equal(expected.ParamName, actual.ParamName);
            Assert.False(File.Exists(workspace.PathFor("v2/contradictory.bin")));
            Assert.False(File.Exists(workspace.PathFor("ic/contradictory.bin")));
        }

        /// <summary>Selecting the header count still conflicts with FWConfig and refuses before either host executes.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public async Task CtrlRamSyntheticHeaderCountConflictWithMatchingSelectionRetainsV2AuthoringRefusal(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-synthetic-config-count");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeHeaderCountConflictInputs(ic);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "4", paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "4", paths, inputs);

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.Null(expected.AcceptedSession);
            Assert.Null(actual.AcceptedSession);
            Assert.Contains(expected.Issues,
                static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Issues"));
        }
    }

    private Dictionary<string, byte[]> SyntheticPerfectCascadeHeaderCountConflictInputs(string ic)
    {
        Dictionary<string, byte[]> inputs = SyntheticPerfectCascadeInputs(ic, 3);
        byte[] reference = inputs[CompositionSlotIds.ReplaceBase];
        int primaryStart = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(reference.AsSpan(0x7038)));
        Assert.True(FirmwareConfigMetadataReader.TryReadAtAbsoluteAddress(reference, primaryStart, out FirmwareConfigMetadata primary));
        V2BuiltInFirmwareSource source = new();
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, source.ReadCtrlRamBaseNvtEndFlag(ic).Require(),
            out FirmwareConfigMetadata backup, out _));
        Assert.Equal((byte)3, primary.ChipNumber);
        Assert.Equal((byte)3, backup.ChipNumber);

        // Change only the header count in this in-memory synthetic Reference; retain both three-chip FWConfig copies.
        reference[0x702B] = 4;
        return inputs;
    }
}
