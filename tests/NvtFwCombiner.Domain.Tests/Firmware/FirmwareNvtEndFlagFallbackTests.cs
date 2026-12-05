// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Firmware;

/// <summary>Pins the one declared-first, bounded NVT end-flag location process.</summary>
public sealed class FirmwareNvtEndFlagFallbackTests
{
    /// <summary>Declared hits retain marker evidence regardless of off-position markers and invalid Backup fields.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaredHitKeepsOriginalBankEvidence(bool corruptVersionBar)
    {
        byte[] image = NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker);
        NvtEndFlagTestData.WriteBackup(image, NvtEndFlagTestData.MovedMarker);
        image[0x3000 + (corruptVersionBar ? FirmwareNvtEndFlag.BackupVersionBarOffset : FirmwareNvtEndFlag.BackupChipCountOffset)] = 0;

        long? marker = FirmwareNvtEndFlag.Locate(image, Resolution(), out int count, out bool fallback);

        Assert.Equal(NvtEndFlagTestData.DeclaredMarker, marker);
        Assert.Equal(1, count);
        Assert.False(fallback);
    }

    /// <summary>A moved flag locates a valid Backup without changing the declared position or its touch authority.</summary>
    [Fact]
    public void MovedFlagUsesTheDeclaredTouchArea()
    {
        FirmwareNvtEndFlagResolution resolution = Resolution();

        long? marker = FirmwareNvtEndFlag.Locate(NvtEndFlagTestData.Image(), resolution, out int count, out bool fallback);

        Assert.Equal(NvtEndFlagTestData.MovedMarker, marker);
        Assert.Equal(1, count);
        Assert.True(fallback);
        Assert.Equal(NvtEndFlagTestData.DeclaredMarker, resolution.EndFlag!.Position.Range.Start);
        Assert.Equal(0x1000, resolution.EndFlag.TouchRange!.Range.Start);
        Assert.Equal(0x4000, resolution.EndFlag.TouchRange.Range.EndExclusive);
    }

    /// <summary>Display markers never participate in the unique touch-area fallback count.</summary>
    [Fact]
    public void FallbackIgnoresCompleteDisplayMarkers()
    {
        byte[] image = NvtEndFlagTestData.Image();
        NvtEndFlagTestData.WriteBackup(image, 0x6FFC);

        Assert.Equal(NvtEndFlagTestData.MovedMarker, FirmwareNvtEndFlag.Locate(image, Resolution(), out int count, out bool fallback));
        Assert.Equal(1, count);
        Assert.True(fallback);
    }

    /// <summary>Zero and several complete markers cannot select an arbitrary Backup.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void MissingOrSeveralMarkersAreRefused(bool several, int expectedCount)
    {
        byte[] image = NvtEndFlagTestData.Image();
        AssertFallbackReadable(image);
        if (several)
        {
            FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x3EFC));
        }
        else
        {
            image.AsSpan(NvtEndFlagTestData.MovedMarker, 4).Clear();
        }

        Assert.Null(FirmwareNvtEndFlag.Locate(image, Resolution(), out int count, out bool fallback));
        Assert.Equal(expectedCount, count);
        Assert.False(fallback);
    }

    /// <summary>A Display marker, an incomplete boundary marker and a Backup preceding TP never become bank evidence.</summary>
    [Theory]
    [InlineData(0x4FFC)]
    [InlineData(0x0FFC)]
    [InlineData(0x17FC)]
    [InlineData(0x3FFE)]
    public void MarkersOutsideCompleteTouchAuthorityAreIgnored(int markerStart)
    {
        byte[] image = NvtEndFlagTestData.Image();
        AssertFallbackReadable(image);
        image.AsSpan(NvtEndFlagTestData.MovedMarker, 4).Clear();
        NvtEndFlagTestData.WriteBackup(image, markerStart);

        Assert.Null(FirmwareNvtEndFlag.Locate(image, Resolution(), out int count, out bool fallback));
        Assert.Equal(0, count);
        Assert.False(fallback);
    }

    /// <summary>A unique touch marker without a valid version complement and positive count is no bank evidence.</summary>
    [Theory]
    [InlineData(FirmwareNvtEndFlag.BackupVersionBarOffset)]
    [InlineData(FirmwareNvtEndFlag.BackupChipCountOffset)]
    public void InvalidFallbackBackupIsTreatedAsNoMarker(int invalidOffset)
    {
        byte[] image = NvtEndFlagTestData.Image();
        AssertFallbackReadable(image);
        image[0x2000 + invalidOffset] = 0;

        Assert.Null(FirmwareNvtEndFlag.Locate(image, Resolution(), out int count, out bool fallback));
        Assert.Equal(0, count);
        Assert.False(fallback);
    }

    /// <summary>Missing touch declarations and failed end-flag resolutions never authorize a search.</summary>
    [Fact]
    public void MissingAuthorityFailsClosed()
    {
        byte[] image = NvtEndFlagTestData.Image();
        AssertFallbackReadable(image);

        Assert.Null(FirmwareNvtEndFlag.Locate(image, NvtEndFlagTestData.Family(false).ResolveNvtEndFlag("map"), out int count, out _));
        Assert.Equal(0, count);
        Assert.Null(FirmwareNvtEndFlag.Locate(image, FirmwareNvtEndFlagResolution.Unresolved, out _, out _));
    }

    /// <summary>Consensus keeps a shared declared position while refusing a fallback without common TP authority.</summary>
    [Fact]
    public void ConsensusTouchDisagreementPreservesDeclaredHit()
    {
        AssertFallbackReadable(NvtEndFlagTestData.Image());
        FirmwareNvtEndFlagResolution common = FirmwareNvtEndFlagResolution.Common(
            [Resolution(), NvtEndFlagTestData.Family(false).ResolveNvtEndFlag("map")]);

        Assert.True(common.Succeeded);
        Assert.Null(common.EndFlag!.TouchRange);
        Assert.Equal(NvtEndFlagTestData.DeclaredMarker, FirmwareNvtEndFlag.Locate(
            NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker), common, out int count, out bool fallback));
        Assert.Equal(1, count);
        Assert.False(fallback);
        Assert.Null(FirmwareNvtEndFlag.Locate(NvtEndFlagTestData.Image(), common, out _, out _));
    }

    /// <summary>Canonical marker-relative metadata uses the same fallback outcome and exact artifact coordinates.</summary>
    [Fact]
    public void MetadataLocatorSharesFallbackEvidence()
    {
        FirmwareFamilyResolutionDefinition family = NvtEndFlagTestData.Family();
        FirmwareMapResolutionInputs inputs = new("NT-SYNTHETIC", "standard-merge", NvtEndFlagTestData.Capacity, null,
            [new FirmwareArtifactPayload("reference-base", NvtEndFlagTestData.Image())]);

        FirmwareMetadataStructureResolution result = family.ResolveMetadataStructure("map", "backup", inputs);

        FirmwareResolvedMetadataStructure resolved = Assert.IsType<FirmwareResolvedMetadataStructure>(result.Resolved);
        Assert.Equal(0x2000, resolved.LocatorOutcome.ResolvedRange.Range.Start);
        Assert.True(resolved.LocatorOutcome.UsesNvtEndFlagFallback);
        Assert.Equal(1, resolved.LocatorOutcome.MarkerMatchCount);
        Assert.Equal(NvtEndFlagTestData.MovedMarker, resolved.LocatorOutcome.SelectedMarkerStart);
    }

    private static FirmwareNvtEndFlagResolution Resolution()
    {
        return NvtEndFlagTestData.Family().ResolveNvtEndFlag("map");
    }

    private static void AssertFallbackReadable(byte[] image)
    {
        Assert.Equal(NvtEndFlagTestData.MovedMarker,
            FirmwareNvtEndFlag.Locate(image, Resolution(), out int count, out bool fallback));
        Assert.Equal(1, count);
        Assert.True(fallback);
    }
}
