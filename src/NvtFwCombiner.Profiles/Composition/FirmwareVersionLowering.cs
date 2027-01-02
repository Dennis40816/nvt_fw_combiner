// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.Composition;

internal static class FirmwareVersionLowering
{
    internal const string RuntimeReferenceFirmwareVersionEditInvalid = "profile.v2.runtime-reference-replace.firmware-version-edit-invalid";

    // Feature: NfcFirmwareVersionEdit
    internal static RuntimeFirmwareVersionEditLowering LowerRuntimeFirmwareVersionEdit(
        string outputSpaceId, string referenceSlotId,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        bool truncatesCtrlRamSources, bool hasProcessor,
        V2RuntimeReferenceReplaceFirmwareVersionEdit? edit,
        IReadOnlyDictionary<string, FirmwareRegion> regionsById, List<CompositionIssue> issues, bool enabled = true)
    {
        if (edit is null)
        {
            return RuntimeFirmwareVersionEditLowering.Empty;
        }

        if (!enabled)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceFirmwareVersionEditInvalid,
                "Firmware version editing is disabled for this IC.", "firmware-version"));
            return RuntimeFirmwareVersionEditLowering.Empty;
        }

        if (resolvedMap.ResolvedMetadataStructures.Any(static structure => structure.LocatorOutcome.UsesNvtEndFlagFallback))
        {
            issues.Add(new CompositionIssue(FirmwareNvtEndFlag.FallbackWriteRefusalCode,
                "Read fallback cannot authorize runtime FWConfig version writes.", "firmware-version"));
            return RuntimeFirmwareVersionEditLowering.Empty;
        }

        if (!truncatesCtrlRamSources ||
            !hasProcessor ||
            edit.SourceFirmwareVersionAndBarRange.Length != 2 ||
            edit.SourceFirmwareSubVersionRange.Length != 1 ||
            !CompiledRegionAccessContract.TryResolveGoverningRegionChain(edit.SourceFirmwareVersionAndBarRange, regionsById, out FirmwareRegion[] versionChain) ||
            !CompiledRegionAccessContract.TryResolveGoverningRegionChain(edit.SourceFirmwareSubVersionRange, regionsById, out FirmwareRegion[] subVersionChain) ||
            versionChain[^1] is not { Owner: FirmwareRegionOwner.Tp, Kind: FirmwareRegionKind.FirmwareConfig } sourceRegion ||
            subVersionChain[^1] is not { Owner: FirmwareRegionOwner.Tp, Kind: FirmwareRegionKind.FirmwareConfig } subVersionRegion ||
            !StringComparer.Ordinal.Equals(sourceRegion.RegionId, subVersionRegion.RegionId) ||
            !TryResolveFirmwareVersionBackupWrites(
                resolvedMap,
                referenceSlotId,
                sourceRegion,
                edit,
                out ByteRange[] postbuildWriteRanges))
        {
            issues.Add(new CompositionIssue(RuntimeReferenceFirmwareVersionEditInvalid,
                "CtrlRAM TP-version edits must bind exact source fields in one canonical firmware-config region.", "firmware-version"));
            return RuntimeFirmwareVersionEditLowering.Empty;
        }

        CompositionOperation Patch(string id, int sequence, ByteRange range, byte[] bytes)
        {
            return CompositionOperation.PatchScalar(id, sequence, outputSpaceId, range, bytes, OverlapPolicy.Reject,
                "Apply the owner-confirmed TP FW version before postbuild.");
        }

        return new RuntimeFirmwareVersionEditLowering(
            [
                Patch("patch-fw-version-and-bar", 10, edit.SourceFirmwareVersionAndBarRange,
                    [edit.FirmwareVersion, unchecked((byte)~edit.FirmwareVersion)]),
                Patch("patch-fw-sub-version", 20, edit.SourceFirmwareSubVersionRange, [edit.FirmwareSubVersion]),
            ],
            postbuildWriteRanges);
    }

    private static bool TryResolveFirmwareVersionBackupWrites(
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        string referenceSlotId,
        FirmwareRegion sourceRegion,
        V2RuntimeReferenceReplaceFirmwareVersionEdit edit,
        out ByteRange[] postbuildWriteRanges)
    {
        long versionOffset = checked(edit.SourceFirmwareVersionAndBarRange.Start - sourceRegion.Range.Start);
        long subVersionOffset = checked(edit.SourceFirmwareSubVersionRange.Start - sourceRegion.Range.Start);
        ByteRange[] candidates =
        [
            .. resolvedMap.ResolvedMetadataStructures
                .Where(structure => StringComparer.Ordinal.Equals(
                    structure.DecodedStructure.ArtifactBindingId,
                    referenceSlotId))
                .SelectMany(structure =>
                {
                    ByteRange envelope = structure.LocatorOutcome.ResolvedRange.Range;
                    ByteRange version = new(checked(envelope.Start + versionOffset), edit.SourceFirmwareVersionAndBarRange.Length);
                    ByteRange subVersion = new(checked(envelope.Start + subVersionOffset), edit.SourceFirmwareSubVersionRange.Length);
                    return envelope.Contains(version) && envelope.Contains(subVersion)
                        ? [version, subVersion]
                        : Array.Empty<ByteRange>();
                }),
        ];
        postbuildWriteRanges = candidates.Length == 2 ? candidates : [];
        return candidates.Length == 2;
    }

    internal static CompiledValidationRequirement[] CreateRuntimeFirmwareVersionValidations(
        V2RuntimeReferenceReplaceFirmwareVersionEdit? edit)
    {
        return edit is not null
            ? [CompiledValidationRequirements.FirmwareConfigBackupVersion(
                "verify-nvt-fwconfig-backup-version", edit.InvalidOutputIssueCode,
                edit.MismatchOutputIssueCode, edit.FirmwareVersion, edit.FirmwareSubVersion)]
            : [];
    }

    internal sealed record RuntimeFirmwareVersionEditLowering(
        CompositionOperation[] Operations,
        ByteRange[] PostbuildWriteRanges)
    {
        internal static RuntimeFirmwareVersionEditLowering Empty { get; } = new([], []);
    }
}
