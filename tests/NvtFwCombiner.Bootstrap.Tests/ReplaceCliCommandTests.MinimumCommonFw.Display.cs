// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Regression coverage for Common FW display compatibility and readable input boundaries.</summary>
/// <summary>Common FW minimum regression coverage through existing owners.</summary>
public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Unchanged IC floors retain the sole category and Number suggestion even below 1.0.0.</summary>
    [Theory]
    [InlineData("NT51917", "51927_1.4.1")]
    [InlineData("NT51923", "51923_1.4.1")]
    [InlineData("NT51927", "51927_1.4.1")]
    [InlineData("NT51928", "51927_1.4.1")]
    public void CommonFwBelowGlobalFloorKeepsUnchangedIcDisplay(string icId, string expectedCategory)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(expectedCategory);

        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 0, 9, 9);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference, out FirmwareConfigMetadata backup));
        Assert.Equal("0.9.9", backup.CommonFwVersion);
        reference[checked((int)backup.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 1;

        FirmwareInspectionSnapshot inspection = FirmwareInspectionTestSupport.InspectFirmware(
            icId, "base.bin", tpPath: null, ctrlRamRequest: null, _ => reference);

        FirmwareConfigMetadataSnapshot metadata = Assert.IsType<FirmwareConfigMetadataSnapshot>(inspection.FirmwareConfig);
        Assert.Equal("0.9.9", metadata.CommonFwVersion);
        Assert.Equal(expectedCategory, metadata.PostbuildCategory);
        FirmwareContextSuggestion suggestion = Assert.IsType<FirmwareContextSuggestion>(inspection.ContextSuggestion);
        Assert.Equal(new FirmwareContextSuggestion(icId, "single", 1, "0.9.9", 0), suggestion);
    }

    /// <summary>The production reader and recompute route accept the readable boundary for every raised IC.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void CommonFwAtIcMinimumRetainsRecomputeAndDisplay(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);

        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 2, 0, 0);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference, out FirmwareConfigMetadata backup));
        Assert.Equal("2.0.0", backup.CommonFwVersion);
        BuiltInIntegrityRecomputeFactsQuery query = new(CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection);

        IntegrityRecomputeFacts facts = query.Resolve(icId, "single", reference);
        bool selected = BuiltInFirmwareInspection.TryResolvePostbuildProfileFromAcceptedBaseForDisplay(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference,
            out LegacyCombinerPostbuildProfile? profile, out string? version);

        Assert.Equal(IntegrityRecomputeAvailability.Declared, facts.Availability);
        Assert.Null(facts.Issue);
        Assert.True(selected);
        Assert.NotNull(profile);
        Assert.Equal("2.0.0", version);
    }

    /// <summary>An absent Backup does not introduce the readable-version refusal on sole-profile ICs.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void CommonFwAbsentRetainsSoleProfileRecomputeAndDisplay(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);

        byte[] reference = new byte[0x40000];
        Assert.False(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference, out _));
        BuiltInIntegrityRecomputeFactsQuery query = new(CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection);

        IntegrityRecomputeFacts facts = query.Resolve(icId, "single", reference);
        bool selected = BuiltInFirmwareInspection.TryResolvePostbuildProfileFromAcceptedBaseForDisplay(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference,
            out LegacyCombinerPostbuildProfile? profile, out string? version);

        Assert.Equal(IntegrityRecomputeAvailability.Declared, facts.Availability);
        Assert.Null(facts.Issue);
        Assert.True(selected);
        Assert.NotNull(profile);
        Assert.Null(version);
    }
}
