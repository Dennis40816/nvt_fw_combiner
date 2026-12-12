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

    private static bool TryResolveNumberTokenForFirmwareConfig(
        ICompositionCapabilityExperience projection,
        string icId,
        FirmwareConfigMetadata firmwareConfig,
        out string? numberToken)
    {
        numberToken = null;
        if (!TryResolvePostbuildProfileForDisplay(
                projection,
                icId,
                firmwareConfig,
                out LegacyCombinerPostbuildProfile? profile) ||
            profile is null)
        {
            return false;
        }

        LegacyCombinerPostbuildPlanSelector[] matches =
        [
            .. profile.PlanSelectors.Where(selector =>
                selector.MatchesReportedChipCount(firmwareConfig.ChipNumber)),
        ];
        if (matches.Length != 1 ||
            !CtrlRamV2RouteRegistry.TryResolve(profile, matches[0].Branch, out _))
        {
            return false;
        }

        numberToken = matches[0].Token;
        return true;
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
            FirmwareConfigMetadataReader.TryReadBackup(image, ResolveCtrlRamBaseNvtEndFlag(firmwareSource, icId),
                out metadata, out _);
    }

    /// <summary>
    /// NVT-END-FLAG-1113-01: a Base is read before a map is selected, so its declaration is the one every CtrlRAM
    /// Replace map of the IC resolves to (NT51950/NT51951: flash [0x36FFC,0x37000)); an IC without CtrlRAM maps, or
    /// whose maps disagree or fail to resolve, is unresolved and its Base FWConfig is unreadable.
    /// </summary>
    internal static FirmwareNvtEndFlagResolution ResolveCtrlRamBaseNvtEndFlag(IBuiltInFirmwareSource firmwareSource, string icId)
    {
        return firmwareSource.ReadCtrlRamBaseNvtEndFlag(icId).Require();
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
        MetadataInspectionSnapshot? snapshot = TryReadCanonicalDpcmi(
            image, tpImage, standardMergeAddressSpaceId, requiresSeparateTp, metadataAuthority);
        if (snapshot is null)
        {
            return default;
        }
        if (DpcmiMetadataProjector.TryProject(snapshot, out DpcmiMetadataFacts dpcmi))
        {
            return (new DpVersionMetadata(dpcmi.VersionToken),
                new CmiDpCodeMetadata(dpcmi.MajorVersion, dpcmi.MinorVersion, dpcmi.JiraNumber,
                    checked((int)dpcmi.ResolvedRange.Start)), null, snapshot);
        }

        // A declared route owns failed and pending reads as well as successful values.
        FirmwareMetadataPrerequisite? prerequisite = snapshot.Results.Single(result =>
            result.PlanEntry.Definition.StructureDefinition.Definition.DefinitionId == DpcmiMetadataContract.StructureId)
            .Resolution?.Prerequisite;
        return (null, null, prerequisite, snapshot);
    }

    private static MetadataInspectionSnapshot? TryReadCanonicalDpcmi(
        byte[] image,
        byte[]? tpImage,
        string? standardMergeAddressSpaceId,
        bool requiresSeparateTp,
        FirmwareMetadataPlanAuthority metadataAuthority)
    {
        ArgumentNullException.ThrowIfNull(metadataAuthority);
        ResolvedMetadataPlan? plan = metadataAuthority.Plan;
        if (!metadataAuthority.IsApplicable || !DeclaresDpcmi(plan) || image.Length == 0)
        {
            return null;
        }

        if (plan!.Definition.FullImageContext is not null)
        {
            return FirmwareMetadataInspector.InspectFullImage(plan,
                new FirmwareArtifactPayload("full-image", image));
        }

        bool requiresTpArtifact = requiresSeparateTp || standardMergeAddressSpaceId == CompositionAddressSpaceIds.DpInput;
        FirmwareArtifactPayload[] artifacts =
        [
            .. plan.Entries.Select(static entry => entry.Definition.SpaceId).Distinct(StringComparer.Ordinal)
                .Where(spaceId => !requiresTpArtifact || tpImage is not null || spaceId != CompositionAddressSpaceIds.TpInput)
                .Select(spaceId => new FirmwareArtifactPayload(spaceId,
                    spaceId == CompositionAddressSpaceIds.TpInput && tpImage is not null ? tpImage : image)),
        ];
        return FirmwareMetadataInspector.Inspect(plan, artifacts);
    }

    private static bool DeclaresDpcmi(ResolvedMetadataPlan? plan)
    {
        return plan?.Entries.Any(entry =>
            StringComparer.Ordinal.Equals(
                entry.Definition.StructureDefinition.Definition.DefinitionId,
                DpcmiMetadataContract.StructureId)) == true;
    }
}
