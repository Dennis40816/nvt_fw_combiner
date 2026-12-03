// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures synthetic FW1 witnesses without promoting them to Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Two-chip FW1 cascade references retain complete public Preview and Build bytes.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    public async Task MeasurementCtrlRam1TwoChipHostsMatchV2(string ic)
    {
        ArgumentNullException.ThrowIfNull(ic);
        using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram1-two-chip");
        Dictionary<string, byte[]> inputs = SyntheticPerfectCascadeInputs(ic, 2);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
            out FirmwareConfigMetadata metadata));
        Assert.StartsWith("1.", metadata.CommonFwVersion, StringComparison.Ordinal);
        output.WriteLine("synthetic: existing Perfect cascade builder; two chips; not Golden");

        await AssertCtrlRamHostRunsEqualAsync(ic, IcNumberSelectionTokens.CascadeTwoToEight, inputs, null, workspace);
    }

    /// <summary>The FW1 single-chip fixture retains complete public Preview and Build bytes.</summary>
    [Fact]
    public async Task MeasurementCtrlRam1SingleChipHostsMatchV2()
    {
        using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram1-single");
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
            static item => item.Policy.Identity.IcId == "NT51932" &&
                item.Policy.Identity.MapVariant == "nt51932-ctrlram-fw1x-single-full-flash");
        CanonicalFormalRouteRuntimeCase witness = Assert.Single(
            CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2));
        Dictionary<string, byte[]> inputs = witness.SlotPaths.ToDictionary(static pair => pair.Key,
            static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
            out FirmwareConfigMetadata metadata));
        Assert.StartsWith("1.", metadata.CommonFwVersion, StringComparison.Ordinal);
        output.WriteLine("synthetic: existing formal-route fixture and replacement pattern; not Golden");

        await AssertCtrlRamHostRunsEqualAsync("NT51932", "single", inputs, null, workspace);
    }
}
