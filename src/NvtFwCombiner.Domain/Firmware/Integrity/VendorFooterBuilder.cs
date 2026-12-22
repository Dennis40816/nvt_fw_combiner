// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Firmware.Integrity;

/// <summary>Builds a footer from supplied values without reading a clock, choosing method codes or appending output.</summary>
internal static class VendorFooterBuilder
{
    private const int YearCenturyOffset = 0;
    private const int YearOffset = 1;
    private const int MonthOffset = 2;
    private const int DayOffset = 3;
    internal const int HourOffset = 4;
    private const int MinuteOffset = 5;
    private const int SecondOffset = 6;
    internal const int MethodOffset = 7;
    internal const int ValueOffset = MethodOffset + 1;
    internal const int ValueLength = 4;
    internal const int ZeroOffset = ValueOffset + ValueLength;
    internal const int Length = ZeroOffset + 4;

    /// <summary>Uses the supplied calendar fields to second precision, without time-zone conversion.</summary>
    internal static VendorFooterBuildResult Build(
        ReadOnlySpan<byte> coveredBytes,
        byte methodCode,
        string? calculatorName,
        DateTime localDateTime)
    {
        return Build(coveredBytes, methodCode, calculatorName, new VendorFooterTimestamp(
            localDateTime.Year,
            localDateTime.Month,
            localDateTime.Day,
            localDateTime.Hour,
            localDateTime.Minute,
            localDateTime.Second));
    }

    /// <summary>Admits years 0000 through 9999 and returns exactly 16 bytes, or a typed error with no footer.</summary>
    internal static VendorFooterBuildResult Build(
        ReadOnlySpan<byte> coveredBytes,
        byte methodCode,
        string? calculatorName,
        VendorFooterTimestamp localDateTime)
    {
        if (localDateTime.Year is < 0 or > 9999)
        {
            return VendorFooterBuildResult.Failure(VendorFooterError.YearOutOfRange);
        }

        if (!IsValidLocalDateTime(localDateTime))
        {
            return VendorFooterBuildResult.Failure(VendorFooterError.InvalidLocalDateTime);
        }

        VendorFooterCalculationResult calculation = VendorFooterCalculator.Calculate(calculatorName, coveredBytes);
        if (calculation.Error is { } error)
        {
            return VendorFooterBuildResult.Failure(error);
        }

        byte[] footer = new byte[Length];
        footer[YearCenturyOffset] = Bcd(localDateTime.Year / 100);
        footer[YearOffset] = Bcd(localDateTime.Year % 100);
        footer[MonthOffset] = Bcd(localDateTime.Month);
        footer[DayOffset] = Bcd(localDateTime.Day);
        footer[HourOffset] = Bcd(localDateTime.Hour);
        footer[MinuteOffset] = Bcd(localDateTime.Minute);
        footer[SecondOffset] = Bcd(localDateTime.Second);
        footer[MethodOffset] = methodCode;
        calculation.FooterValue.CopyTo(footer.AsSpan(ValueOffset, ValueLength));
        return VendorFooterBuildResult.Success(footer, calculation);
    }

    /// <summary>Decodes the shared format from an exactly Length-byte tail, without calculating its value.</summary>
    internal static bool TryReadFormat(ReadOnlySpan<byte> footer, out byte methodCode, out VendorFooterTimestamp timestamp)
    {
        methodCode = footer[MethodOffset];
        timestamp = default;
        if (footer[ZeroOffset..].IndexOfAnyExcept((byte)0) >= 0)
        {
            return false;
        }

        Span<int> fields = stackalloc int[MethodOffset];
        for (int index = 0; index < fields.Length; index++)
        {
            int high = footer[index] >> 4;
            int low = footer[index] & 0x0F;
            if (high > 9 || low > 9)
            {
                return false;
            }

            fields[index] = (high * 10) + low;
        }

        timestamp = new VendorFooterTimestamp(
            (fields[YearCenturyOffset] * 100) + fields[YearOffset], fields[MonthOffset], fields[DayOffset],
            fields[HourOffset], fields[MinuteOffset], fields[SecondOffset]);
        return IsValidLocalDateTime(timestamp);
    }

    private static bool IsValidLocalDateTime(VendorFooterTimestamp value)
    {
        // Gregorian leap years repeat every 400 years; DateTime itself cannot accept year zero.
        return value.Month is >= 1 and <= 12 &&
            value.Day >= 1 &&
            value.Day <= DateTime.DaysInMonth(value.Year == 0 ? 400 : value.Year, value.Month) &&
            value.Hour is >= 0 and < 24 &&
            value.Minute is >= 0 and < 60 &&
            value.Second is >= 0 and < 60;
    }

    private static byte Bcd(int value)
    {
        return (byte)(((value / 10) << 4) | (value % 10));
    }
}
