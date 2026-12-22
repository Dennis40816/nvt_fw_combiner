// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Read support for supplied footer bytes, independent of payload integrity verification.</summary>
public enum VendorFooterParseState
{
    /// <summary>A valid format with method code 0x0.</summary>
    Supported,
    /// <summary>The method code is not supported for input field inspection.</summary>
    NotSupported,
    /// <summary>The footer length, format or typed calendar value is invalid.</summary>
    Invalid,
}

/// <summary>A named stored field; non-calendar values are exposed as raw hex.</summary>
public sealed record VendorFooterField
{
    internal VendorFooterField(string name, ReadOnlySpan<byte> bytes)
    {
        Name = name;
        RawBytes = bytes.ToArray();
    }

    /// <summary>Format field name, independent of UI localization.</summary>
    public string Name { get; }

    /// <summary>Owned copy in original byte order.</summary>
    public ReadOnlyMemory<byte> RawBytes { get; }
}

/// <summary>All stored fields plus typed calendar values when format decoding succeeds.</summary>
public sealed record VendorFooterParseResult
{
    internal VendorFooterParseResult(VendorFooterParseState state, byte? methodCode,
        IReadOnlyList<VendorFooterField> fields, DateOnly? date, TimeOnly? time, string? reasonCode)
    {
        State = state;
        MethodCode = methodCode;
        Fields = fields;
        Date = date;
        Time = time;
        ReasonCode = reasonCode;
    }

    /// <summary>Supported, unsupported method, or invalid footer.</summary>
    public VendorFooterParseState State { get; }

    /// <summary>Stored method code, absent if the supplied bytes do not reach it.</summary>
    public byte? MethodCode { get; }

    /// <summary>Date, Time, Method, Value and Zero, in storage order; empty for a wrong length.</summary>
    public IReadOnlyList<VendorFooterField> Fields { get; }

    /// <summary>Decoded Gregorian date; null when invalid or outside DateOnly's year range.</summary>
    public DateOnly? Date { get; }

    /// <summary>Decoded local time without time-zone conversion; null when invalid.</summary>
    public TimeOnly? Time { get; }

    /// <summary>Stable reason code for unsupported or invalid input; null when supported.</summary>
    public string? ReasonCode { get; }
}
