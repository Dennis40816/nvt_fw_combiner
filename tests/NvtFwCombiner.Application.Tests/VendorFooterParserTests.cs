// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Synthetic footer bytes exercise typed fields and normal input failures without firmware files.</summary>
public sealed class VendorFooterParserTests
{
    /// <summary>Supported inspection preserves every field, owns its raw bytes and exposes the typed local date and time.</summary>
    [Fact]
    public void SupportedFooterExposesAllFieldsAndTypedDate()
    {
        byte[] bytes = Convert.FromHexString("2024022912345600DAFEFFFF00000000");

        VendorFooterParseResult result = VendorFooterParser.Parse(bytes);

        Assert.Equal(VendorFooterParseState.Supported, result.State);
        Assert.Equal((byte)0, result.MethodCode);
        Assert.Null(result.ReasonCode);
        Assert.Equal(new DateOnly(2024, 2, 29), result.Date);
        Assert.Equal(new TimeOnly(12, 34, 56), result.Time);
        Assert.Equal(["Date", "Time", "Method", "Value", "Zero"], result.Fields.Select(static field => field.Name));
        Assert.Equal(["20240229", "123456", "00", "DAFEFFFF", "00000000"], result.Fields.Select(static field => Convert.ToHexString(field.RawBytes.Span)));
        Assert.Equal(bytes, result.Fields.SelectMany(static field => field.RawBytes.ToArray()).ToArray());
        Assert.Equal(Convert.FromHexString("2024022912345600DAFEFFFF00000000"), bytes);
        bytes[0] = 0;
        Assert.Equal("20240229", Convert.ToHexString(result.Fields[0].RawBytes.Span));
    }

    /// <summary>Every other method is retained for display with an explicit unsupported state and all fields.</summary>
    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    [InlineData((byte)3)]
    [InlineData((byte)4)]
    public void OtherMethodCodesAreNotSupported(byte method)
    {
        byte[] bytes = Convert.FromHexString("2026121712345600DAFEFFFF00000000");
        bytes[7] = method;

        VendorFooterParseResult result = VendorFooterParser.Parse(bytes);

        Assert.Equal(VendorFooterParseState.NotSupported, result.State);
        Assert.Equal(method, result.MethodCode);
        Assert.Equal("input.vendor-footer.method-not-supported", result.ReasonCode);
        Assert.Equal(new DateOnly(2026, 12, 17), result.Date);
        Assert.Equal(new TimeOnly(12, 34, 56), result.Time);
        Assert.Equal(bytes, result.Fields.SelectMany(static field => field.RawBytes.ToArray()).ToArray());
    }

    /// <summary>Empty and truncated input returns a stable length failure without throwing.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("20261217123456")]
    [InlineData("2026121712345600DAFEFFFF000000")]
    public void ShortFooterIsInvalid(string hex)
    {
        VendorFooterParseResult result = VendorFooterParser.Parse(Convert.FromHexString(hex));

        Assert.Equal(VendorFooterParseState.Invalid, result.State);
        Assert.Equal("input.vendor-footer.invalid-length", result.ReasonCode);
        Assert.Empty(result.Fields);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
    }

    /// <summary>All-zero bytes, malformed BCD, invalid dates, invalid times and a nonzero tail retain raw fields.</summary>
    [Theory]
    [InlineData("00000000000000000000000000000000")]
    [InlineData("2026121712345A00DAFEFFFF00000000")]
    [InlineData("2026022912345600DAFEFFFF00000000")]
    [InlineData("2026121724345600DAFEFFFF00000000")]
    [InlineData("2026121712345600DAFEFFFF00000001")]
    public void MalformedFooterIsInvalidAndRetainsRawFields(string hex)
    {
        byte[] bytes = Convert.FromHexString(hex);

        VendorFooterParseResult result = VendorFooterParser.Parse(bytes);

        Assert.Equal(VendorFooterParseState.Invalid, result.State);
        Assert.Equal((byte)0, result.MethodCode);
        Assert.Equal("input.vendor-footer.invalid-format", result.ReasonCode);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
        Assert.Equal(bytes, result.Fields.SelectMany(static field => field.RawBytes.ToArray()).ToArray());
    }
}
