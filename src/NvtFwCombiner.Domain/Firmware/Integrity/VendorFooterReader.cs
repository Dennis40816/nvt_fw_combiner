// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Firmware.Integrity;

/// <summary>Recognizes declared INX footers in supplied bytes without changing the input.</summary>
public static class VendorFooterReader
{
    /// <summary>Complete appended footer length in bytes.</summary>
    public const int Length = VendorFooterBuilder.Length;

    /// <summary>Time starts after the four BCD date bytes.</summary>
    public const int TimeOffset = VendorFooterBuilder.HourOffset;

    /// <summary>Method code follows the three BCD time bytes.</summary>
    public const int MethodOffset = VendorFooterBuilder.MethodOffset;

    /// <summary>The four stored value bytes follow the method code.</summary>
    public const int ValueOffset = VendorFooterBuilder.ValueOffset;

    /// <summary>The final four bytes must be zero.</summary>
    public const int ZeroOffset = VendorFooterBuilder.ZeroOffset;

    /// <summary>A formatted, declared footer does not match the payload calculation.</summary>
    public const string ValueMismatchIssueCode = "input.vendor-footer.value-mismatch";

    /// <summary>Decodes an exact footer through the shared format owner; malformed bytes return false.</summary>
    public static bool TryReadFormat(ReadOnlySpan<byte> footer, out byte methodCode, out VendorFooterTimestamp timestamp)
    {
        methodCode = default;
        timestamp = default;
        return footer.Length == Length && VendorFooterBuilder.TryReadFormat(footer, out methodCode, out timestamp);
    }

    /// <summary>
    /// Recognizes only declared complete FlashCode lengths plus the footer length and declared method codes.
    /// A non-footer retains the entire file. A formatted footer with a wrong value refuses admission.
    /// </summary>
    public static VendorFooterReadResult Read(
        ReadOnlySpan<byte> fileBytes,
        IReadOnlyCollection<long> payloadLengths,
        IReadOnlyDictionary<byte, string> declaredMethods)
    {
        ArgumentNullException.ThrowIfNull(payloadLengths);
        ArgumentNullException.ThrowIfNull(declaredMethods);
        VendorFooterReadResult unchanged = new(fileBytes.Length, null, null);
        int payloadLength = fileBytes.Length - VendorFooterBuilder.Length;
        if (payloadLength <= 0 || !payloadLengths.Contains(payloadLength))
        {
            return unchanged;
        }

        ReadOnlySpan<byte> footer = fileBytes[payloadLength..];
        if (!TryReadFormat(footer, out byte methodCode, out VendorFooterTimestamp timestamp) ||
            !declaredMethods.TryGetValue(methodCode, out string? algorithm))
        {
            return unchanged;
        }

        VendorFooterBuildResult rebuilt = VendorFooterBuilder.Build(fileBytes[..payloadLength], methodCode, algorithm, timestamp);
        return rebuilt.Error is { } error
            ? new VendorFooterReadResult(null, null, new CompositionIssue(
                CompositionIssueCodes.InputVendorFooterCalculationFailed, $"The declared INX footer calculation failed: {error}."))
            : rebuilt.Bytes.SequenceEqual(footer)
            ? new VendorFooterReadResult(payloadLength, (methodCode, algorithm), null,
                (timestamp.Year, timestamp.Month, timestamp.Day), (timestamp.Hour, timestamp.Minute, timestamp.Second),
                footer.Slice(VendorFooterBuilder.ValueOffset, VendorFooterBuilder.ValueLength).ToArray())
            : new VendorFooterReadResult(null, null, new CompositionIssue(ValueMismatchIssueCode,
                "The INX footer format and declared length match, but its value does not match the FlashCode payload."));
    }
}

/// <summary>Payload file offsets and a detected method, or a refusal without an admitted payload.</summary>
public sealed record VendorFooterReadResult
{
    internal VendorFooterReadResult(
        int? payloadLength,
        (byte Code, string Algorithm)? method,
        CompositionIssue? issue,
        (int Year, int Month, int Day)? date = null,
        (int Hour, int Minute, int Second)? time = null,
        ReadOnlyMemory<byte>? value = null)
    {
        Date = date;
        Time = time;
        Value = value;
        PayloadRange = payloadLength is > 0 ? new ByteRange(0, payloadLength.Value) : null;
        Method = method;
        Issue = issue;
    }

    /// <summary>Checked half-open range in the supplied file bytes; absent for an empty file or a refusal.</summary>
    public ByteRange? PayloadRange { get; }

    /// <summary>The declared code and algorithm for later method preselection; absent when no footer is admitted.</summary>
    public (byte Code, string Algorithm)? Method { get; }

    /// <summary>The calendar date stored in the recognized footer; absent when no footer is admitted.</summary>
    public (int Year, int Month, int Day)? Date { get; }

    /// <summary>The local time stored in the recognized footer; absent when no footer is admitted.</summary>
    public (int Hour, int Minute, int Second)? Time { get; }

    /// <summary>A copy of the stored value bytes in their original order; absent when no footer is admitted.</summary>
    public ReadOnlyMemory<byte>? Value { get; }

    /// <summary>Refusal code and explanation, or null for an admitted payload (including no footer).</summary>
    public CompositionIssue? Issue { get; }

    /// <summary>True for a recognized footer or an unchanged file with no footer.</summary>
    public bool Succeeded => Issue is null;
}
