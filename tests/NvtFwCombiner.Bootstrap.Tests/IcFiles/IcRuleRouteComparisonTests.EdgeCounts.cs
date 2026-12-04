// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends synthetic cascade coverage without treating an open selector range as finite.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets the remaining byte-representable counts for the six open cascade maps.</summary>
    public static TheoryData<string, byte, int, int> EdgeCascadeCountCases()
    {
        TheoryData<string, byte, int, int> rows = [];
        (string Ic, byte Major)[] intervals = [("NT51923", 1), ("NT51926", 1), ("NT51926", 2)];
        int[] capacities = [0x3C000, 0x40000];
        foreach ((string ic, byte major) in intervals)
        {
            foreach (int capacity in capacities)
            {
                for (int count = 2; count <= byte.MaxValue; count++)
                {
                    // The existing synthetic host theory already requires success for these three counts.
                    if (count is 3 or 9 or byte.MaxValue)
                    {
                        continue;
                    }
                    rows.Add(ic, major, count, capacity);
                }
            }
        }
        Assert.Equal(1506, rows.Count);
        return rows;
    }

    /// <summary>Synthetic native counts require successful complete Preview and Build parity on both hosts.</summary>
    internal async Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
    {
        ArgumentNullException.ThrowIfNull(ic);
        using TempWorkspace workspace = TempWorkspace.Create("edge-cascade-native-count");
        Dictionary<string, byte[]> inputs = Synthetic923926CascadeInputs(ic, major, checked((byte)count), capacity);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        ActiveSessionSnapshot session = PrepareCtrlRamHost(v2, ic, IcNumberSelectionTokens.Cascade, paths, inputs, null);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        TopologySelection topology = Assert.IsType<TopologySelection>(
            capability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection);
        output.WriteLine($"synthetic, not Golden: {ic}/FW{major}/reference-base length={capacity}/native count={count}");

        Assert.Equal(count, topology.ChipCount);
        await AssertCtrlRamHostRunsEqualAsync(ic, IcNumberSelectionTokens.Cascade, inputs, null, workspace);
    }

    /// <summary>Gets version edits for every bounded count, including the two alias-family rows.</summary>
    public static TheoryData<string, int> EdgeBoundedCascadeVersionCases()
    {
        TheoryData<string, int> rows = [];
        rows.AddRange(CtrlRamDeclaredCascadeCounts().Where(static row => row.Data is not ("NT51932", 3)));
        rows.Add("NT51919", 2);
        rows.Add("NT51929", 2);
        rows.Add("NT51932", 2);
        Assert.Equal(20, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Synthetic version edits at counts two through eight retain the exact V2 postbuild preparation exception.</summary>
        [Theory]
        [MemberData(nameof(EdgeBoundedCascadeVersionCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task EdgeBoundedCascadeVersionHostsMatchV2(string ic, int count)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("edge-bounded-cascade-version");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeInputs(ic, count);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
                CtrlRamV2RouteRegistry.ResolveBaseNvtEndFlag(ic), out FirmwareConfigMetadata original, out _));
            CtrlRamFirmwareVersionDraftState draft = new(unchecked((byte)(original.FirmwareVersion + 1)), original.FirmwareSubVersion);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden: {ic}/cascade_2to8/native count={count}/version edit");

            await Comparison.AssertPostbuildPreparationRefusalAsync(ic, IcNumberSelectionTokens.CascadeTwoToEight, inputs, draft, workspace);
        }
    }
}
