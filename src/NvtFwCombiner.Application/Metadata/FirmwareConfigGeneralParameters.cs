using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Metadata;

/// <summary>
/// Stable source references used by the semantic FirmwareConfig projection.
/// The complete 36-field physical definition remains solely in the canonical profile data.
/// </summary>
internal static class FirmwareConfigGeneralParametersContract
{
    /// <summary>Canonical all-IC metadata structure identity.</summary>
    public const string StructureId = "firmware-config-general-parameters";

    public const string TpFirmwareVersion = "tp-firmware-version";
    public const string TpFirmwareVersionComplement = "tp-firmware-version-complement";
    public const string TpFirmwareVersionComplementRelation = "firmware-version-complement";
    public const string SensorCountX = "sensor-count-x";
    public const string SensorCountY = "sensor-count-y";
    public const string DisplayResolutionX = "display-resolution-x";
    public const string DisplayResolutionY = "display-resolution-y";
    public const string MaximumOperableFingers = "maximum-operable-fingers";
    public const string ReportIrqType = "report-irq-type";
    public const string EventBufferFormatVersion = "event-buffer-format-version";
    public const string TpFirmwareSubVersion = "tp-firmware-subversion";
    public const string TpResolutionX = "tp-resolution-x";
    public const string TpResolutionY = "tp-resolution-y";
    /// <summary>All-IC <c>u8Chip_Num</c> at structure-relative offset <c>0x017</c>.</summary>
    public const string ObservedIcCount = FirmwareConfigGeneralParametersFacts.ObservedIcCountFieldId;
    public const string OutermostIcMasterEnable = "outermost-ic-master-enable";
    public const string CascadeEnable = "cascade-enable";
    public const string CommonFirmwareMajorVersion = CommonFirmwareVersionMetadata.MajorFieldId;
    public const string CommonFirmwareMinorVersion = CommonFirmwareVersionMetadata.MinorFieldId;
    public const string CommonFirmwareAdditionalVersion = CommonFirmwareVersionMetadata.AdditionalFieldId;
    public const string Pid = "pid";
}

/// <summary>Owner-defined values stored by FirmwareConfig <c>u8IRQ_Type</c>.</summary>
public enum FirmwareConfigReportIrqMode : byte
{
    /// <summary>ATTN reports on the falling edge.</summary>
    AttentionEdgeFalling = 0x00,

    /// <summary>ATTN reports on the rising edge.</summary>
    AttentionEdgeRising = 0x01,

    /// <summary>ATTN reports while the signal level is low.</summary>
    LevelLow = 0x10,

    /// <summary>ATTN reports while the signal level is high.</summary>
    LevelHigh = 0x11,
}

/// <summary>Semantic projection selected from the complete common General Parameters prefix.</summary>
public sealed record FirmwareConfigGeneralParametersFacts(
    byte TpFirmwareVersion,
    byte TpFirmwareVersionComplement,
    bool IsTpFirmwareVersionComplementValid,
    byte SensorCountX,
    byte SensorCountY,
    ushort DisplayResolutionX,
    ushort DisplayResolutionY,
    byte MaximumOperableFingers,
    byte ReportIrqType,
    byte TpFirmwareSubVersion,
    ushort TpResolutionX,
    ushort TpResolutionY,
    byte ObservedIcCount,
    byte OutermostIcMasterEnable,
    byte CommonFirmwareMajorVersion,
    byte CommonFirmwareMinorVersion,
    byte CommonFirmwareAdditionalVersion,
    ushort Pid,
    byte CascadeEnable)
{
    /// <summary>Profile field id of the IC count, so clients can name the field another input waits for.</summary>
    public const string ObservedIcCountFieldId = "observed-ic-count";

    /// <summary>Optional display byte from the same decoded canonical structure; absent is not Common.</summary>
    public byte? EventBufferFormatVersion { get; init; }

    /// <summary>
    /// Typed meaning for a known <c>u8IRQ_Type</c> byte; null preserves an
    /// owner-unknown value for inspection instead of discarding the structure.
    /// </summary>
    public FirmwareConfigReportIrqMode? ReportIrqMode
    {
        get
        {
            var mode = (FirmwareConfigReportIrqMode)ReportIrqType;
            return Enum.IsDefined(mode) ? mode : null;
        }
    }

    /// <summary>Whether <c>u8BC_EN</c> uses its owner-defined binary encoding.</summary>
    public bool IsOutermostIcMasterEnableValid =>
        OutermostIcMasterEnable is 0 or 1;

    /// <summary>Whether FirmwareConfig requests the outermost IC as Master.</summary>
    public bool UseOutermostIcAsMaster => OutermostIcMasterEnable == 1;

    /// <summary>Three-byte common firmware version.</summary>
    public string CommonFirmwareVersion =>
        new Domain.Firmware.CommonFirmwareVersion(CommonFirmwareMajorVersion,
            CommonFirmwareMinorVersion, CommonFirmwareAdditionalVersion).ToString();
}

/// <summary>One report-safe canonical FirmwareConfig inspection diagnostic.</summary>
public sealed record FirmwareConfigInspectionDiagnostic(string Code, string Message);

/// <summary>One canonical field source, retained so multiple classified maps can agree without selecting a route.</summary>
internal sealed record CanonicalEventBufferFieldObservation(
    byte Value,
    string FamilyContentHash,
    string StructureId,
    string DefinitionId,
    string ArtifactBindingId,
    FirmwareAddressedRange FieldRange,
    FirmwareMetadataLocatorKind LocatorKind,
    long? SelectedMarkerStart);

internal sealed record CanonicalGeneralParametersObservation(
    FirmwareConfigGeneralParametersFacts Facts, CanonicalEventBufferFieldObservation? EventBuffer);

/// <summary>Projects canonical FirmwareConfig facts without selecting IC, IC Count, family, or route.</summary>
public static class FirmwareConfigGeneralParametersProjector
{
    private const string MarkerCountMismatchCode = "firmware-config.marker-count-mismatch";

    /// <summary>Projects common display facts from one canonical structure without per-profile field selection.</summary>
    public static FirmwareConfigGeneralParametersFacts? ReadGeneralParameters(
        ResolvedMetadataPlan plan, ReadOnlyMemory<byte> image, long expectedStructureStart)
    {
        return ReadFacts(plan, image, expectedStructureStart, out _, out _);
    }

    internal static CanonicalGeneralParametersObservation? ReadObservation(
        ResolvedMetadataPlan plan, ReadOnlyMemory<byte> image, long expectedStructureStart)
    {
        ArgumentNullException.ThrowIfNull(plan);
        FirmwareConfigGeneralParametersFacts? facts = ReadFacts(plan, image, expectedStructureStart,
            out MetadataPlanEntry? entry, out FirmwareResolvedMetadataStructure? resolved);
        if (facts is null || entry is null || resolved is null)
        {
            return null;
        }

        FirmwareMetadataField? field = entry.StructureDefinition.Fields.SingleOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.FieldId,
                FirmwareConfigGeneralParametersContract.EventBufferFormatVersion));
        if (facts.EventBufferFormatVersion is not { } raw || field is null)
        {
            return new(facts with { EventBufferFormatVersion = null }, null);
        }

        FirmwareAddressedRange structureRange = resolved.LocatorOutcome.ResolvedRange;
        string sourceHash = entry.IcContext?.IcIdentity is { } identity
            ? identity.Receipt.Tree.TreeDigest
            : (entry.FamilySource ?? throw new CompilationContextRefusalException(
                "compilation.context.family-required", "IC metadata has no firmware family identity."))
                .FamilyContentHash;
        return new(facts, new CanonicalEventBufferFieldObservation(raw, sourceHash,
            entry.StructureDefinition.StructureId, entry.StructureDefinition.Definition.DefinitionId,
            entry.StructureDefinition.ArtifactBindingId,
            new FirmwareAddressedRange(structureRange.AddressSpaceId,
                new ByteRange(checked(structureRange.Range.Start + field.Range.Start), field.Range.Length)),
            resolved.LocatorOutcome.LocatorKind, resolved.LocatorOutcome.SelectedMarkerStart));
    }

    /// <summary>Projects exactly one successful canonical General Parameters inspection.</summary>
    public static bool TryProject(
        MetadataInspectionSnapshot snapshot,
        out FirmwareConfigGeneralParametersFacts facts)
    {
        return TryProjectCore(snapshot, bindingId: null, out facts);
    }

    /// <summary>Projects canonical General Parameters selected by one exact profile binding.</summary>
    public static bool TryProject(
        MetadataInspectionSnapshot snapshot,
        string bindingId,
        out FirmwareConfigGeneralParametersFacts facts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        return TryProjectCore(snapshot, bindingId, out facts);
    }

    private static bool TryProjectCore(
        MetadataInspectionSnapshot snapshot,
        string? bindingId,
        out FirmwareConfigGeneralParametersFacts facts)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        facts = null!;
        MetadataInspectionResult? result = snapshot.FindSingle(FirmwareConfigGeneralParametersContract.StructureId, bindingId);
        return result is { State: MetadataInspectionState.Value } &&
            result.Resolution?.Resolved?.DecodedStructure is { } decoded &&
            TryProjectDecoded(decoded, result.PlanEntry.Definition.StructureDefinition, out facts);
    }

    private static bool TryProjectDecoded(FirmwareDecodedMetadataStructure decoded,
        FirmwareMetadataStructure structure, out FirmwareConfigGeneralParametersFacts facts)
    {
        facts = null!;
        if (!decoded.TryReadByte(FirmwareConfigGeneralParametersContract.TpFirmwareVersion, out byte firmwareVersion) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.TpFirmwareVersionComplement, out byte firmwareVersionBar) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.SensorCountX, out byte algorithmSensorCountX) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.SensorCountY, out byte algorithmSensorCountY) ||
            !decoded.TryReadUInt16(FirmwareConfigGeneralParametersContract.DisplayResolutionX, out ushort displayResolutionX) ||
            !decoded.TryReadUInt16(FirmwareConfigGeneralParametersContract.DisplayResolutionY, out ushort displayResolutionY) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.MaximumOperableFingers, out byte maximumFingerCount) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.ReportIrqType, out byte reportInterruptType) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.TpFirmwareSubVersion, out byte firmwareSubVersion) ||
            !decoded.TryReadUInt16(FirmwareConfigGeneralParametersContract.TpResolutionX, out ushort touchPanelResolutionX) ||
            !decoded.TryReadUInt16(FirmwareConfigGeneralParametersContract.TpResolutionY, out ushort touchPanelResolutionY) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.ObservedIcCount, out byte observedIcCount) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.OutermostIcMasterEnable, out byte outermostIcMasterEnable) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.CascadeEnable, out byte cascadeEnable) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.CommonFirmwareMajorVersion, out byte commonFirmwareMajorVersion) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.CommonFirmwareMinorVersion, out byte commonFirmwareMinorVersion) ||
            !decoded.TryReadByte(FirmwareConfigGeneralParametersContract.CommonFirmwareAdditionalVersion, out byte commonFirmwareAdditionalVersion) ||
            !decoded.TryReadUInt16(FirmwareConfigGeneralParametersContract.Pid, out ushort novatekProjectId))
        {
            return false;
        }

        FirmwareDecodedMetadataRelation? complementRelation =
            decoded.Relations.SingleOrDefault(relation =>
            StringComparer.Ordinal.Equals(
                relation.RelationId,
                FirmwareConfigGeneralParametersContract.TpFirmwareVersionComplementRelation));
        if (complementRelation is not
            {
                Kind: FirmwareMetadataFieldRelationKind.BitwiseComplement,
            } ||
            !StringComparer.Ordinal.Equals(
                complementRelation.SourceFieldId,
                FirmwareConfigGeneralParametersContract.TpFirmwareVersion) ||
            !StringComparer.Ordinal.Equals(
                complementRelation.RelatedFieldId,
                FirmwareConfigGeneralParametersContract.TpFirmwareVersionComplement))
        {
            return false;
        }

        facts = new FirmwareConfigGeneralParametersFacts(
            firmwareVersion,
            firmwareVersionBar,
            complementRelation.IsSatisfied,
            algorithmSensorCountX,
            algorithmSensorCountY,
            displayResolutionX,
            displayResolutionY,
            maximumFingerCount,
            reportInterruptType,
            firmwareSubVersion,
            touchPanelResolutionX,
            touchPanelResolutionY,
            observedIcCount,
            outermostIcMasterEnable,
            commonFirmwareMajorVersion,
            commonFirmwareMinorVersion,
            commonFirmwareAdditionalVersion,
            novatekProjectId,
            cascadeEnable)
        {
            EventBufferFormatVersion = structure.Fields.SingleOrDefault(static field =>
                field.FieldId == FirmwareConfigGeneralParametersContract.EventBufferFormatVersion) is { WidthBytes: 1, Encoding: FirmwareMetadataEncoding.UnsignedInteger } && decoded.TryReadByte(
                FirmwareConfigGeneralParametersContract.EventBufferFormatVersion, out byte eventBuffer)
                ? eventBuffer : null,
        };
        return true;
    }

    /// <summary>Creates the exact owner-approved marker-count diagnostic when cardinality rejects.</summary>
    public static bool TryCreateDiagnostic(
        MetadataInspectionSnapshot snapshot,
        out FirmwareConfigInspectionDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        diagnostic = null!;
        MetadataInspectionResult? result = snapshot.FindSingle(FirmwareConfigGeneralParametersContract.StructureId, bindingId: null);
        if (result?.Resolution is not
            {
                Failure: FirmwareMetadataStructureResolutionFailure.MarkerCardinalityMismatch,
                ObservedMarkerMatchCount: { } count,
            })
        {
            return false;
        }

        diagnostic = new FirmwareConfigInspectionDiagnostic(
            MarkerCountMismatchCode,
            FormattableString.Invariant(
                $"Expected exactly one NVT marker (00 4E 56 54), but found {count}."));
        return true;
    }

    internal static FirmwareConfigGeneralParametersFacts? ReadFacts(ResolvedMetadataPlan plan,
        ReadOnlyMemory<byte> image, long? expectedStructureStart,
        out MetadataPlanEntry? entry, out FirmwareResolvedMetadataStructure? resolved,
        MetadataInspectionSnapshot? inspection = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        entry = null;
        resolved = null;
        MetadataPlanEntry[] entries =
        [
            .. plan.Entries.Select(static item => item.Definition)
                .Where(candidate => StringComparer.Ordinal.Equals(candidate.StructureDefinition.Definition.DefinitionId,
                    FirmwareConfigGeneralParametersContract.StructureId))
                .Take(2),
        ];
        if (entries.Length != 1)
        {
            return null;
        }

        entry = entries[0];
        if (plan.Definition.FullImageContext is { } fullImage)
        {
            if (image.Length != fullImage.View.ImageMap.CapacityBytes) { return null; }
            MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.InspectFullImage(plan,
                new FirmwareArtifactPayload(entry.SpaceId, image.Span));
            resolved = snapshot.FindSingle(FirmwareConfigGeneralParametersContract.StructureId, entry.BindingId)?.Resolution?.Resolved;
        }
        else
        {
            if (image.Length > entry.ImageMap.CapacityBytes ||
                !StringComparer.Ordinal.Equals(entry.SpaceId, entry.StructureDefinition.ArtifactBindingId))
            {
                return null;
            }
            resolved = plan.ReadSource(entry, image, inspection);
        }
        return resolved is null ||
            (expectedStructureStart is { } expected && resolved.LocatorOutcome.ResolvedRange.Range.Start != expected) ||
            !TryProjectDecoded(resolved.DecodedStructure, entry.StructureDefinition, out FirmwareConfigGeneralParametersFacts facts)
                ? null : facts;
    }
}
