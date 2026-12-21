// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Inspects supplied footer bytes through the existing Domain format owner, without altering input or validating payload integrity.</summary>
public static class VendorFooterParser
{
    /// <summary>Returns typed fields and read support; short or malformed footers return Invalid with a reason.</summary>
    public static VendorFooterParseResult Parse(ReadOnlySpan<byte> footer)
    {
        byte? methodCode = footer.Length > VendorFooterReader.MethodOffset ? footer[VendorFooterReader.MethodOffset] : null;
        if (footer.Length != VendorFooterReader.Length)
        {
            return new(VendorFooterParseState.Invalid, methodCode, [], null, null, "input.vendor-footer.invalid-length");
        }

        IReadOnlyList<VendorFooterField> fields = Array.AsReadOnly<VendorFooterField>(
        [
            new("Date", footer[..VendorFooterReader.TimeOffset]),
            new("Time", footer[VendorFooterReader.TimeOffset..VendorFooterReader.MethodOffset]),
            new("Method", footer[VendorFooterReader.MethodOffset..VendorFooterReader.ValueOffset]),
            new("Value", footer[VendorFooterReader.ValueOffset..VendorFooterReader.ZeroOffset]),
            new("Zero", footer[VendorFooterReader.ZeroOffset..]),
        ]);
        if (!VendorFooterReader.TryReadFormat(footer, out byte code, out VendorFooterTimestamp timestamp))
        {
            return new(VendorFooterParseState.Invalid, methodCode, fields, null, null, "input.vendor-footer.invalid-format");
        }

        if (timestamp.Year == 0)
        {
            return new(VendorFooterParseState.Invalid, code, fields, null, null, "input.vendor-footer.date-out-of-range");
        }

        DateOnly date = new(timestamp.Year, timestamp.Month, timestamp.Day);
        TimeOnly time = new(timestamp.Hour, timestamp.Minute, timestamp.Second);
        return code == 0
            ? new(VendorFooterParseState.Supported, code, fields, date, time, null)
            : new(VendorFooterParseState.NotSupported, code, fields, date, time, "input.vendor-footer.method-not-supported");
    }
}
