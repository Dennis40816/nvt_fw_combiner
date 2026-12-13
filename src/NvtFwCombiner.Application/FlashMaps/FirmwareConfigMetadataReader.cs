using System.Buffers.Binary;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.FlashMaps;

/// <summary>Extracts stable display facts from the FWConfig structure embedded in a flash image.</summary>
public static class FirmwareConfigMetadataReader
{
    /// <summary>Stable nonblocking diagnostic for read evidence found away from the declared flag.</summary>
    public const string FallbackNoticeCode = "firmware-config.end-flag-fallback";

    /// <summary>A read fallback cannot relocate any declared Backup-derived write.</summary>
    public const string FallbackWriteRefusalCode = FirmwareNvtEndFlag.FallbackWriteRefusalCode;

    /// <summary>Reports one bank-local fallback observation; a declared hit emits no notice.</summary>
    public static CompositionIssue? CreateFallbackNotice(FirmwareConfigMetadata metadata, string bank)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bank);
        return metadata.UsesNvtEndFlagFallback
            ? CreateFallbackNoticeAt(checked(metadata.StructureStart - FirmwareNvtEndFlag.BackupStartOffsetFromMarker), bank)
            : null;
    }

    internal static CompositionIssue CreateFallbackNoticeAt(long markerStart, string bank)
    {
        return new CompositionIssue(FallbackNoticeCode,
            $"{bank}: NVT end flag found by TP-area fallback at 0x{markerStart:X} (artifact-local coordinates).",
            bank, CompositionIssueSeverity.Warning);
    }

    /// <summary>Preserves declared write authority when metadata is read through a fallback.</summary>
    public static CompositionIssue? CreateFallbackWriteRefusal(FirmwareConfigMetadata metadata, string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return metadata.UsesNvtEndFlagFallback
            ? new CompositionIssue(FallbackWriteRefusalCode,
                "A fallback NVT end flag supplies read evidence only; Backup-derived writes require an authorized layout and processor declaration.",
                operationId)
            : null;
    }

    /// <summary>
    /// Reads FWConfig facts from an absolute address for evidence and inspection only.
    /// Runtime consumers must use
    /// <see cref="TryReadBackup(ReadOnlySpan{byte}, FirmwareNvtEndFlagResolution, out FirmwareConfigMetadata, out int)"/>.
    /// </summary>
    public static bool TryReadAtAbsoluteAddress(
        ReadOnlySpan<byte> image,
        long structureStart,
        out FirmwareConfigMetadata metadata)
    {
        return TryDecode(image, structureStart, null, out metadata);
    }

    private static bool TryDecode(ReadOnlySpan<byte> image, long structureStart,
        FirmwareConfigGeneralParametersFacts? facts, out FirmwareConfigMetadata metadata)
    {
        metadata = default;
        if (structureStart < 0 ||
            structureStart > int.MaxValue ||
            structureStart + FirmwareConfigLayout.RequiredLength > image.Length)
        {
            return false;
        }

        int start = (int)structureStart;
        byte firmwareVersion = facts?.TpFirmwareVersion ?? image[start + FirmwareConfigLayout.FirmwareVersionOffset];
        byte firmwareVersionBar = facts?.TpFirmwareVersionComplement ?? image[start + FirmwareConfigLayout.FirmwareVersionBarOffset];
        FirmwareConfigHardwareMetadata hardware = new(
            image[start + FirmwareConfigLayout.FreeRunModeOffset],
            image[start + FirmwareConfigLayout.SyncTypeOffset],
            image[start + FirmwareConfigLayout.SenseTerminalCountOffset],
            image[start + FirmwareConfigLayout.TouchPanelTerminalCountNormalOffset],
            image[start + FirmwareConfigLayout.TouchPanelTerminalCountSelfOffset],
            image[start + FirmwareConfigLayout.I2cDeviceAddressOffset],
            image[start + FirmwareConfigLayout.InterpolationStepXOffset],
            image[start + FirmwareConfigLayout.InterpolationStepYOffset],
            BinaryPrimitives.ReadUInt16LittleEndian(image[(start + FirmwareConfigLayout.S2dSensorDotsOffset)..]),
            image[start + FirmwareConfigLayout.MaxZoneCountOffset],
            unchecked((sbyte)image[start + FirmwareConfigLayout.InterpolationStartOffsetXOffset]),
            unchecked((sbyte)image[start + FirmwareConfigLayout.InterpolationStartOffsetYOffset]),
            image[start + FirmwareConfigLayout.MaxFingerCountOffset],
            ReadGipTable(image, start + FirmwareConfigLayout.GipBeforeLeftOffset),
            ReadGipTable(image, start + FirmwareConfigLayout.GipBeforeRightOffset),
            ReadGipTable(image, start + FirmwareConfigLayout.GipAfterLeftOffset),
            ReadGipTable(image, start + FirmwareConfigLayout.GipAfterRightOffset));

        metadata = new FirmwareConfigMetadata(
            structureStart,
            firmwareVersion,
            firmwareVersionBar,
            facts?.IsTpFirmwareVersionComplementValid ?? (unchecked((byte)~firmwareVersion) == firmwareVersionBar),
            facts?.TpFirmwareSubVersion ?? image[start + FirmwareConfigLayout.FirmwareSubVersionOffset],
            facts?.ObservedIcCount ?? image[start + FirmwareConfigLayout.ChipNumberOffset],
            facts?.CommonFirmwareMajorVersion ?? image[start + FirmwareConfigLayout.CommonFwMajorVersionOffset],
            facts?.CommonFirmwareMinorVersion ?? image[start + FirmwareConfigLayout.CommonFwMinorVersionOffset],
            facts?.CommonFirmwareAdditionalVersion ?? image[start + FirmwareConfigLayout.CommonFwAdditionalVersionOffset],
            facts?.Pid ?? BinaryPrimitives.ReadUInt16LittleEndian(image[(start + FirmwareConfigLayout.ProjectIdOffset)..]),
            hardware);
        return true;
    }

    /// <summary>
    /// Reads the canonical FWConfig Backup located at the unique NVT End Flag terminal byte minus
    /// <c>0xFFF</c>. Multiple complete exact NVT markers are rejected to avoid selecting an ambiguous source.
    /// Migration-only whole-image compatibility read (NVT-END-FLAG-1113-01); runtime consumers must use
    /// <see cref="TryReadBackup(ReadOnlySpan{byte}, FirmwareNvtEndFlagResolution, out FirmwareConfigMetadata, out int)"/>.
    /// </summary>
    public static bool TryReadBackup(ReadOnlySpan<byte> image, out FirmwareConfigMetadata metadata)
    {
        return TryReadBackup(image, out metadata, out _);
    }

    /// <summary>
    /// Reads the canonical FWConfig Backup and reports the complete exact NVT marker count for diagnostics.
    /// Existing whole-image compatibility read. Production code reads through a
    /// <see cref="FirmwareNvtEndFlagResolution"/>; this overload is deleted with the empty migration inventory.
    /// </summary>
    public static bool TryReadBackup(
        ReadOnlySpan<byte> image,
        out FirmwareConfigMetadata metadata,
        out int markerCount)
    {
        long? marker = FirmwareNvtEndFlag.LocateCompatibility(image, out markerCount);
        return TryReadLocated(image, marker, false, null, out metadata);
    }

    /// <summary>
    /// Reads the canonical Backup through the shared Domain locator. The declared position wins unchanged;
    /// a missing marker falls back only inside a declared TP area, with unique-marker and Backup validity checks.
    /// Migration-inventory layouts retain their compatibility read; unresolved declarations remain unreadable.
    /// </summary>
    public static bool TryReadBackup(
        ReadOnlySpan<byte> image,
        FirmwareNvtEndFlagResolution resolution,
        out FirmwareConfigMetadata metadata,
        out int markerCount)
    {
        long? marker = FirmwareNvtEndFlag.Locate(image, resolution, out markerCount, out bool usedFallback);
        return TryReadLocated(image, marker, usedFallback, null, out metadata);
    }

    /// <summary>
    /// Reads the Backup and declared general parameters from the same capture. Only the same NVT declaration
    /// can supply the Backup location. A different search policy must independently select the same start.
    /// </summary>
    public static bool TryReadBackup(ReadOnlyMemory<byte> image, FirmwareNvtEndFlagResolution resolution,
        ResolvedMetadataPlan? plan, out FirmwareConfigMetadata metadata, out int markerCount,
        out FirmwareConfigGeneralParametersFacts? facts, MetadataInspectionSnapshot? inspection = null)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        if (plan is null || image.IsEmpty || !resolution.Succeeded)
        {
            facts = null;
            return TryReadBackup(image.Span, resolution, out metadata, out markerCount);
        }

        FirmwareConfigGeneralParametersFacts? declared = FirmwareConfigGeneralParametersProjector.ReadFacts(
            plan, image, null, out _, out FirmwareResolvedMetadataStructure? resolved, inspection);
        FirmwareMetadataLocatorOutcome? location = resolved?.LocatorOutcome;
        long? marker;
        bool usedFallback;
        if (location?.EndFlag is { } flag && flag == resolution.EndFlag)
        {
            marker = location.SelectedMarkerStart;
            markerCount = location.MarkerMatchCount!.Value;
            usedFallback = location.UsesNvtEndFlagFallback;
        }
        else
        {
            marker = FirmwareNvtEndFlag.Locate(image.Span, resolution, out markerCount, out usedFallback);
        }
        if (marker is not { } found ||
            location?.ResolvedRange.Range.Start != checked(found + FirmwareNvtEndFlag.BackupStartOffsetFromMarker))
        {
            declared = null;
        }
        bool readable = TryReadLocated(image.Span, marker, usedFallback, declared, out metadata);
        facts = readable ? declared : null;
        return readable;
    }

    private static bool TryReadLocated(ReadOnlySpan<byte> image, long? marker, bool usedFallback,
        FirmwareConfigGeneralParametersFacts? facts, out FirmwareConfigMetadata metadata)
    {
        metadata = default;
        if (marker is not { } found ||
            !TryDecode(image, checked(found + FirmwareNvtEndFlag.BackupStartOffsetFromMarker), facts, out metadata))
        {
            return false;
        }
        metadata = metadata with { UsesNvtEndFlagFallback = usedFallback };
        return true;
    }

    private static FirmwareConfigGipTable ReadGipTable(ReadOnlySpan<byte> image, int start)
    {
        return new FirmwareConfigGipTable(
            BinaryPrimitives.ReadUInt32LittleEndian(image[start..]),
            BinaryPrimitives.ReadUInt32LittleEndian(image[(start + FirmwareConfigLayout.GipTableWordLength)..]),
            BinaryPrimitives.ReadUInt32LittleEndian(image[(start + (2 * FirmwareConfigLayout.GipTableWordLength))..]),
            BinaryPrimitives.ReadUInt32LittleEndian(image[(start + (3 * FirmwareConfigLayout.GipTableWordLength))..]));
    }
}

/// <summary>Display-oriented facts extracted from a flash image FWConfig structure.</summary>
public readonly record struct FirmwareConfigMetadata(
    long StructureStart,
    byte FirmwareVersion,
    byte FirmwareVersionBar,
    bool IsFirmwareVersionBarValid,
    byte FirmwareSubVersion,
    byte ChipNumber,
    byte CommonFwMajorVersion,
    byte CommonFwMinorVersion,
    byte CommonFwAdditionalVersion,
    ushort ProjectId,
    FirmwareConfigHardwareMetadata Hardware)
{
    /// <summary>Read evidence came from a moved flag; it cannot authorize a Backup-derived write.</summary>
    public bool UsesNvtEndFlagFallback { get; init; }

    /// <summary>Common FW semantic version bytes.</summary>
    public string CommonFwVersion =>
        FormattableString.Invariant(
            $"{CommonFwMajorVersion}.{CommonFwMinorVersion}.{CommonFwAdditionalVersion}");
}

/// <summary>Common-FW hardware facts defined by <c>ST_PUB_FW_CONFIG</c> offsets <c>0x029..0x07B</c>.</summary>
public readonly record struct FirmwareConfigHardwareMetadata(
    byte FreeRunMode,
    byte SyncType,
    byte SenseTerminalCount,
    byte TouchPanelTerminalCountNormal,
    byte TouchPanelTerminalCountSelf,
    byte I2cDeviceAddress,
    byte InterpolationStepX,
    byte InterpolationStepY,
    ushort S2dSensorDots,
    byte MaxZoneCount,
    sbyte InterpolationStartOffsetX,
    sbyte InterpolationStartOffsetY,
    byte MaxFingerCount,
    FirmwareConfigGipTable GipBeforeLeft,
    FirmwareConfigGipTable GipBeforeRight,
    FirmwareConfigGipTable GipAfterLeft,
    FirmwareConfigGipTable GipAfterRight);

/// <summary>Four little-endian GIP table words for one timing/direction group.</summary>
public readonly record struct FirmwareConfigGipTable(
    uint Table0,
    uint Table1,
    uint Table2,
    uint Table3);
