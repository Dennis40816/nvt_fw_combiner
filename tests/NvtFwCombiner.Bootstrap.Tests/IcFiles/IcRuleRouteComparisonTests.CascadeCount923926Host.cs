// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares synthetic NT51923/NT51926 cascade inputs; these are not canonical Golden cases.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Synthetic inputs retain complete V2 output parity. The numeric int.MaxValue rows prepare the same plan and share V2's execution refusal.</summary>
        [Theory]
        [InlineData("NT51923", 1, 3, 0x3C000)]
        [InlineData("NT51923", 1, 9, 0x3C000)]
        [InlineData("NT51923", 1, 255, 0x3C000)]
        [InlineData("NT51923", 1, int.MaxValue, 0x3C000)]
        [InlineData("NT51923", 1, 3, 0x40000)]
        [InlineData("NT51923", 1, 9, 0x40000)]
        [InlineData("NT51923", 1, 255, 0x40000)]
        [InlineData("NT51923", 1, int.MaxValue, 0x40000)]
        [InlineData("NT51923", 2, 3, 0x3C000)]
        [InlineData("NT51923", 2, 9, 0x3C000)]
        [InlineData("NT51923", 2, 255, 0x3C000)]
        [InlineData("NT51923", 2, int.MaxValue, 0x3C000)]
        [InlineData("NT51923", 2, 3, 0x40000)]
        [InlineData("NT51923", 2, 9, 0x40000)]
        [InlineData("NT51923", 2, 255, 0x40000)]
        [InlineData("NT51923", 2, int.MaxValue, 0x40000)]
        [InlineData("NT51926", 1, 3, 0x3C000)]
        [InlineData("NT51926", 1, 9, 0x3C000)]
        [InlineData("NT51926", 1, 255, 0x3C000)]
        [InlineData("NT51926", 1, int.MaxValue, 0x3C000)]
        [InlineData("NT51926", 1, 3, 0x40000)]
        [InlineData("NT51926", 1, 9, 0x40000)]
        [InlineData("NT51926", 1, 255, 0x40000)]
        [InlineData("NT51926", 1, int.MaxValue, 0x40000)]
        [InlineData("NT51926", 2, 3, 0x3C000)]
        [InlineData("NT51926", 2, 9, 0x3C000)]
        [InlineData("NT51926", 2, 255, 0x3C000)]
        [InlineData("NT51926", 2, int.MaxValue, 0x3C000)]
        [InlineData("NT51926", 2, 3, 0x40000)]
        [InlineData("NT51926", 2, 9, 0x40000)]
        [InlineData("NT51926", 2, 255, 0x40000)]
        [InlineData("NT51926", 2, int.MaxValue, 0x40000)]
        public async Task CascadeCountNt51923Nt51926SyntheticHostMatchesV2(string ic, byte major, int count, int capacity)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("cascade-923926-host");
            byte baseCount = count == int.MaxValue ? (byte)0 : checked((byte)count);
            string number = count == int.MaxValue ? count.ToString(CultureInfo.InvariantCulture) : "cascade";
            Dictionary<string, byte[]> inputs = Synthetic923926CascadeInputs(ic, major, baseCount, capacity);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, ic, number, paths, inputs, null);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
            TopologySelection topology = Assert.IsType<TopologySelection>(
                capability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection);
            Assert.Equal(count, topology.ChipCount);

            if (count != int.MaxValue)
            {
                await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, null, workspace);
                return;
            }

            // V2 accepts the numeric text while preparing but refuses it at execution, so IC must refuse it the same way.
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            ActiveSessionSnapshot actual = PrepareCtrlRamHost(current, ic, number, paths, inputs, null);
            ResolvedCapability actualCapability = Assert.IsType<ResolvedCapability>(actual.ExactCapability);
            Assert.Empty(CompositionDifferences(
                CompiledComposition.CreateV2(capability.CompiledComposition.Plan, capability.CompiledComposition.V2Details),
                CompiledComposition.CreateV2(actualCapability.CompiledComposition.Plan, actualCapability.CompiledComposition.V2Details)));
            ArgumentException expectedRefusal = await Assert.ThrowsAsync<ArgumentException>(
                () => ExecuteCtrlRamHostAsync(v2, expected, ic, number, paths, false, workspace.PathFor("preview.bin")));
            ArgumentException actualRefusal = await Assert.ThrowsAsync<ArgumentException>(
                () => ExecuteCtrlRamHostAsync(current, actual, ic, number, paths, false, workspace.PathFor("preview.bin")));
            Assert.Equal(expectedRefusal.Message, actualRefusal.Message);
        }
    }

    private static Dictionary<string, byte[]> Synthetic923926CascadeInputs(string ic, byte major, byte count, int capacity)
    {
        Dictionary<string, byte[]> inputs = Nt51925CascadeInputs(major, count);
        byte[] seed = inputs[CompositionSlotIds.ReplaceBase];
        byte[] reference = new byte[capacity];
        // Reference-base space: reuse the synthetic code and cascade header builder, then relocate its FWConfig page.
        seed.AsSpan(0, 0x22000).CopyTo(reference);
        seed.AsSpan(0x2F000, 0x1000).CopyTo(reference.AsSpan(0x3B000, 0x1000));
        seed.AsSpan(0x2F000, 0x800).CopyTo(reference.AsSpan(0x22000, 0x800));
        string profileId = ic == "NT51923"
            ? "nt51923-ctrlram-replace-fw141-cascade3"
            : $"nt51926-ctrlram-replace-fw{(major == 1 ? "141" : "200")}-runtime-cascade";
        IReadOnlyList<FirmwareImageMap> maps = BuiltInV2BundleRegistry.All[$"{ic.ToLowerInvariant()}-ctrlram-replace-candidate"]
            .GetMapVariants(profileId, "0.4.0", ic, ExperienceIds.CtrlRamReplace, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        FirmwareImageMap map = Assert.Single(maps, map => map.CapacityBytes == capacity);
        Nt51925SingleIcSyntheticBuildTests.SetHeaderRegion(reference, map, "fw-config-source", 0x38, null);
        Nt51925SingleIcSyntheticBuildTests.SetHeaderRegion(reference, map, "normal-ctrlram", 0x48, null);
        Nt51925SingleIcSyntheticBuildTests.SetHeaderRegion(reference, map, "mp-ctrlram", 0x58, null);
        ByteRange headerCopy = Assert.Single(map.Regions, static region => region.RegionId == "header-copy").Range;
        reference.AsSpan(0, checked((int)headerCopy.Length)).CopyTo(reference.AsSpan(checked((int)headerCopy.Start)));
        inputs[CompositionSlotIds.ReplaceBase] = reference;
        return inputs;
    }
}
