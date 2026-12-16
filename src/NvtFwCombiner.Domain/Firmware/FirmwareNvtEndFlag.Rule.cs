// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Firmware;

internal enum FirmwareNvtEndFlagRuleKind
{
    DlmEnd,
    DiffDlmEnd,
}

/// <summary>Exact metadata bindings for the two supported end rules; DiffSize includes the full slave stride.</summary>
internal sealed record FirmwareNvtEndFlagRule(
    FirmwareNvtEndFlagRuleKind Kind, string HeaderStructureId, string DlmStartFieldId, string DlmSizeFieldId,
    string? DiffStartFieldId = null, string? DiffSizeFieldId = null,
    string? ChipCountStructureId = null, string? ChipCountFieldId = null)
{
    internal void Validate(FirmwareImageMap map, Dictionary<string, FirmwareMetadataStructure> structures)
    {
        ClosedEnum.ThrowIfUndefined(Kind, "Unknown NVT end-flag rule kind.");
        DomainInvariant.Reject(map.TpReadArea is null, "An NVT rule requires a declared TP read area.");
        FirmwareMetadataStructure header = RequireField(HeaderStructureId, DlmStartFieldId);
        _ = RequireField(HeaderStructureId, DlmSizeFieldId);
        RequireAddress(DlmStartFieldId);
        if (Kind == FirmwareNvtEndFlagRuleKind.DiffDlmEnd)
        {
            _ = RequireField(HeaderStructureId, DiffStartFieldId);
            _ = RequireField(HeaderStructureId, DiffSizeFieldId);
            FirmwareMetadataStructure count = RequireField(ChipCountStructureId, ChipCountFieldId);
            DomainInvariant.Reject(count.ArtifactBindingId != header.ArtifactBindingId,
                "The IC count must be available from the same artifact before locating Backup.");
            RequireAddress(DiffStartFieldId!);
        }
        else
        {
            DomainInvariant.Reject(DiffStartFieldId is not null || DiffSizeFieldId is not null ||
                ChipCountStructureId is not null || ChipCountFieldId is not null,
                "The DLM end rule cannot bind DiffDLM fields.");
        }
        FirmwareMarkerRelativeLocator[] locators = [.. structures.Values.Select(static structure => structure.Locator)
            .OfType<FirmwareMarkerRelativeLocator>().Where(static locator =>
                locator.MarkerBytes.Bytes.SequenceEqual(FirmwareNvtEndFlag.MarkerBytes))];
        DomainInvariant.Reject(locators.Length == 0 || locators.Any(static locator =>
            locator.ResultOffset != FirmwareNvtEndFlag.BackupStartOffsetFromMarker ||
            locator.Selection is not FirmwareUniqueMarkerSelection || locator.SearchRange.Range.Length == 4),
            "An NVT rule requires canonical bounded Backup locators, without a competing fixed position.");

        FirmwareMetadataStructure RequireField(string? structureId, string? fieldId)
        {
            DomainInvariant.Reject(structureId is null || !structures.ContainsKey(structureId), "Unknown NVT rule structure.");
            FirmwareMetadataStructure structure = structures[structureId];
            DomainInvariant.Reject(structure.Locator is not (FirmwareAbsoluteRangeLocator or FirmwareRegionRelativeLocator) ||
                !structure.Fields.Any(field => field.FieldId == fieldId && field.Encoding == FirmwareMetadataEncoding.UnsignedInteger),
                "NVT rule fields must be unsigned and readable before Backup location.");
            return structure;
        }

        void RequireAddress(string fieldId)
        {
            DomainInvariant.Reject(header.Definition.TypedDefinition is not FirmwareTpFlashHeaderDefinition typed ||
                !typed.FieldSemantics.Any(field => field.FieldId == fieldId &&
                    field.StoredAddress?.AddressSpaceId == map.AddressSpaceId),
                "NVT start addresses must declare the artifact-local map address space.");
        }
    }
}

public sealed partial record FirmwareNvtEndFlag
{
    internal static FirmwareNvtEndFlagResolution FromRule(FirmwareImageMap map, FirmwareArtifactPayload artifact,
        Func<FirmwareMetadataStructure, FirmwareMetadataStructureResolution> resolve)
    {
        FirmwareNvtEndFlagRule rule = map.NvtEndFlagRule!;
        FirmwareMetadataStructure[] structures = [.. map.MetadataSetBindings.SelectMany(static binding => binding.Value.Structures)];
        FirmwareDecodedMetadataStructure? Read(string id)
        {
            FirmwareMetadataStructure structure = structures.First(candidate => candidate.StructureId == id);
            return structure.ArtifactBindingId == artifact.ArtifactId ? resolve(structure).Resolved?.DecodedStructure : null;
        }
        FirmwareDecodedMetadataStructure? header = Read(rule.HeaderStructureId);
        if (header is null)
        {
            return FirmwareNvtEndFlagResolution.Unresolved;
        }
        ulong start = header[rule.DlmStartFieldId].UnsignedIntegerValue!.Value;
        ulong size = header[rule.DlmSizeFieldId].UnsignedIntegerValue!.Value;
        ulong records = 1;
        if (rule.Kind == FirmwareNvtEndFlagRuleKind.DiffDlmEnd)
        {
            ulong? count = Read(rule.ChipCountStructureId!)?[rule.ChipCountFieldId!].UnsignedIntegerValue;
            if (count is null or 0)
            {
                return FirmwareNvtEndFlagResolution.Unresolved;
            }
            if (count > 1)
            {
                start = header[rule.DiffStartFieldId!].UnsignedIntegerValue!.Value;
                size = header[rule.DiffSizeFieldId!].UnsignedIntegerValue!.Value;
                records = count.Value - 1;
            }
        }
        ByteRange touch = map.TpReadArea!.Range;
        // Bound before multiplication: header carriers may be full-width unsigned integers.
        if (size == 0 || start < (ulong)touch.Start || start >= (ulong)touch.EndExclusive ||
            records > ((ulong)touch.EndExclusive - start) / size)
        {
            return FirmwareNvtEndFlagResolution.Unresolved;
        }
        long backup = checked(((long)(start + (size * records)) + 0xFFF) & ~0xFFFL);
        long marker = checked(backup - BackupStartOffsetFromMarker);
        ByteRange position = new(marker, Marker.Length);
        return !touch.Contains(new ByteRange(backup, 0x1000)) || position.EndExclusive > artifact.LengthBytes
            ? FirmwareNvtEndFlagResolution.Unresolved
            : FirmwareNvtEndFlagResolution.Declared(new FirmwareNvtEndFlag(new FirmwareAddressedRange(map.AddressSpaceId, position), map.TpReadArea));
    }
}
