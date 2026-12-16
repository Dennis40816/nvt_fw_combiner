using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInFirmwareInspection
{
    /// <summary>Reads FWConfig display metadata from the canonical NVT-located Backup in a selected firmware image.</summary>
    internal static FirmwareConfigMetadataSnapshot? TryReadFirmwareConfigMetadata(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        byte[]? image = TryReadFirmwareImage(path);
        return image is null
            ? null
            : ReadFirmwareConfigMetadata(firmwareSource, projection, icId, image);
    }

    internal static bool TryReadFirmwareConfigBackupMetadata(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        string path,
        out FirmwareConfigMetadata metadata)
    {
        metadata = default;
        if (!projection.IsKnownIcId(icId))
        {
            return false;
        }

        byte[]? image = TryReadFirmwareImage(path);
        return image is not null && TryReadFirmwareConfigBackupMetadata(
            firmwareSource,
            projection,
            icId,
            image,
            out metadata);
    }

    internal static byte[]? TryReadFirmwareImage(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    internal static bool TryReadFirmwareConfigBackupMetadata(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        ReadOnlySpan<byte> image,
        out FirmwareConfigMetadata metadata)
    {
        metadata = default;
        return projection.IsKnownIcId(icId) &&
            FirmwareConfigMetadataReader.TryReadBackup(image, ResolveCtrlRamBaseNvtEndFlag(firmwareSource, icId, image),
                out metadata, out _);
    }

    /// <summary>
    /// NVT-END-FLAG-1113-01: before selecting an execution map, resolve every CtrlRAM Replace map of the IC
    /// against the Base bytes and require agreement (NT51950/NT51951: flash [0x36FFC,0x37000)); an IC without maps, or
    /// whose maps disagree or fail to resolve, is unresolved and its Base FWConfig is unreadable.
    /// </summary>
    internal static FirmwareNvtEndFlagResolution ResolveCtrlRamBaseNvtEndFlag(
        IBuiltInFirmwareSource firmwareSource, string icId, ReadOnlySpan<byte> baseBytes)
    {
        return firmwareSource.ReadCtrlRamBaseNvtEndFlag(icId, baseBytes).Require();
    }

    internal static LegacyCombinerPostbuildProfile? ResolveDeclaredPostbuildProfileForDisplay(
        string icId)
    {
        IReadOnlyList<LegacyCombinerPostbuildProfile> profiles =
            BuiltInPostbuildProfileCatalog.GetProfiles(IcIdentifier.Normalize(icId));
        return profiles.Count == 0 ? null : profiles[0];
    }

    internal static bool TryResolvePostbuildProfileFromAcceptedBaseForDisplay(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        ReadOnlySpan<byte> acceptedBaseBytes,
        out LegacyCombinerPostbuildProfile? postbuildProfile,
        out string? commonFwVersion)
    {
        FirmwareConfigMetadata? metadata =
            TryReadFirmwareConfigBackupMetadata(
                firmwareSource,
                projection,
                icId,
                acceptedBaseBytes,
                out FirmwareConfigMetadata parsed)
                    ? parsed
                    : null;
        commonFwVersion = metadata?.CommonFwVersion;
        return TryResolvePostbuildProfileForDisplay(
            projection,
            icId,
            metadata,
            out postbuildProfile);
    }

    private static (
        DpVersionMetadata? Version,
        CmiDpCodeMetadata? Cmi,
        FirmwareMetadataPrerequisite? Prerequisite,
        MetadataInspectionSnapshot? Snapshot)
        ReadDpMetadata(
            byte[] image,
            byte[]? tpImage,
            string? standardMergeAddressSpaceId,
            bool requiresSeparateTp,
            FirmwareMetadataPlanAuthority metadataAuthority)
    {
        if (!DpcmiMetadataProjector.TryReadCanonicalDpcmi(
                image,
                tpImage,
                standardMergeAddressSpaceId,
                requiresSeparateTp,
                metadataAuthority,
                out DpcmiMetadataFacts? dpcmi,
                out FirmwareMetadataPrerequisite? prerequisite,
                out MetadataInspectionSnapshot? snapshot) ||
            snapshot is null)
        {
            return default;
        }

        // A declared route owns failed and pending reads as well as successful values.
        return dpcmi is null
            ? (null, null, prerequisite, snapshot)
            : (
                new DpVersionMetadata(dpcmi.VersionToken),
                new CmiDpCodeMetadata(
                    dpcmi.MajorVersion,
                    dpcmi.MinorVersion,
                    dpcmi.JiraNumber,
                    checked((int)dpcmi.ResolvedRange.Start)),
                null,
                snapshot);
    }
}
