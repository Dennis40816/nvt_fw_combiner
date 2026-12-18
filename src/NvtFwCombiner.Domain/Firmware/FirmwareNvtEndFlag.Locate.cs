// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Firmware;

public sealed partial record FirmwareNvtEndFlag
{
    /// <summary>Typed refusal when read evidence cannot authorize a Backup-derived write.</summary>
    public const string FallbackWriteRefusalCode = "firmware-config.end-flag-fallback-write-unavailable";

    /// <summary>Reviewed FWConfig version offset shared with the compatibility metadata decoder.</summary>
    public const int BackupVersionOffset = 0;

    /// <summary>Reviewed FWConfig complement offset.</summary>
    public const int BackupVersionBarOffset = 1;

    /// <summary>Reviewed FWConfig native IC count offset.</summary>
    public const int BackupChipCountOffset = 0x17;

    /// <summary>Complete compatibility metadata read length, including hardware fields.</summary>
    public const int BackupReadLength = 0x7C;

    /// <summary>
    /// Locates read evidence only. A declared hit retains its original validity semantics. A fallback requires
    /// exactly one complete marker inside the declared TP area and a valid Backup; it grants no write authority.
    /// The inventory-only compatibility state retains its previous whole-artifact read.
    /// </summary>
    public static long? Locate(ReadOnlySpan<byte> image, FirmwareNvtEndFlagResolution resolution,
        out int markerCount, out bool usedFallback)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        markerCount = 0;
        usedFallback = false;
        if (!resolution.Succeeded)
        {
            return null;
        }
        if (resolution.EndFlag is not { } declared)
        {
            return resolution.SearchArea is { Range: { } area }
                ? LocateInTpArea(image, area, out markerCount, out usedFallback)
                : LocateCompatibility(image, out markerCount);
        }
        ByteRange position = declared.Position.Range;
        if (position.EndExclusive <= image.Length &&
            image.Slice(checked((int)position.Start), Marker.Length).SequenceEqual(MarkerBytes))
        {
            markerCount = 1;
            return position.Start;
        }
        return declared.TouchRange is { Range: { } touch }
            ? LocateInTpArea(image, touch, out markerCount, out usedFallback)
            : null;
    }

    private static long? LocateInTpArea(ReadOnlySpan<byte> image, ByteRange touch,
        out int markerCount, out bool usedFallback)
    {
        markerCount = 0;
        usedFallback = false;
        if (touch.EndExclusive > image.Length)
        {
            return null;
        }
        (int fallbackCount, long found, _) = FindMarkerMatches(image, touch, MarkerBytes);
        markerCount = fallbackCount;
        if (markerCount != 1)
        {
            return null;
        }
        long backupStart = checked(found + BackupStartOffsetFromMarker);
        if (backupStart < touch.Start || backupStart + BackupReadLength > touch.EndExclusive ||
            !HasValidBackup(image, checked((int)backupStart)))
        {
            markerCount = 0;
            return null;
        }
        usedFallback = true;
        return found;
    }

    private static bool HasValidBackup(ReadOnlySpan<byte> image, int start)
    {
        return image[start + BackupVersionBarOffset] == unchecked((byte)~image[start + BackupVersionOffset]) &&
            image[start + BackupChipCountOffset] > 0;
    }

    /// <summary>Inventory-only whole-artifact location, shared by the retained compatibility entrances.</summary>
    public static long? LocateCompatibility(ReadOnlySpan<byte> image, out int markerCount)
    {
        markerCount = 0;
        if (image.IsEmpty)
        {
            return null;
        }
        (int count, long first, _) = FindMarkerMatches(image, new ByteRange(0, image.Length), MarkerBytes);
        markerCount = count;
        return count == 1 ? first : null;
    }

    /// <summary>Shared bounded exact-marker scan for compatibility and canonical metadata readers.</summary>
    public static (int Count, long FirstStart, long LastStart) FindMarkerMatches(
        ReadOnlySpan<byte> image, ByteRange searchRange, ReadOnlySpan<byte> marker)
    {
        ReadOnlySpan<byte> search = image.Slice(checked((int)searchRange.Start), checked((int)searchRange.Length));
        int count = 0;
        long first = -1;
        long last = -1;
        for (int offset = 0; offset <= search.Length - marker.Length; offset++)
        {
            if (!search.Slice(offset, marker.Length).SequenceEqual(marker))
            {
                continue;
            }
            long absoluteStart = checked(searchRange.Start + offset);
            if (count == 0)
            {
                first = absoluteStart;
            }
            last = absoluteStart;
            count = checked(count + 1);
        }
        return (count, first, last);
    }
}
