// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Domain.Tests.Firmware.Integrity;

/// <summary>Independent fixed synthetic bytes exercise INX footer recognition without building expected tails.</summary>
public sealed class VendorFooterReaderTests
{
    private static readonly IReadOnlyDictionary<byte, string> Methods = new Dictionary<byte, string>
    {
        [0] = "checksum32",
        [1] = "crc32",
        [2] = "md5",
        [3] = "sha1",
        [4] = "sha256",
    };

    /// <summary>A built footer exposes every stored date, time, method and integrity-value field.</summary>
    [Fact]
    public void BuiltFooterRoundTripsEveryField()
    {
        byte[] payload = [0x61, 0x62, 0x63];
        DateTime timestamp = new(2026, 12, 17, 12, 34, 56, DateTimeKind.Unspecified);
        VendorFooterBuildResult built = VendorFooterBuilder.Build(payload, 2, "md5", timestamp);
        Assert.True(built.Succeeded);
        byte[] file = [.. payload, .. built.Bytes];

        VendorFooterReadResult result = VendorFooterReader.Read(file, [payload.Length], Methods);

        Assert.True(result.Succeeded);
        Assert.Null(result.Issue);
        Assert.Equal(new ByteRange(0, payload.Length), result.PayloadRange);
        Assert.Equal(((byte)2, "md5"), result.Method);
        Assert.Equal((2026, 12, 17), result.Date);
        Assert.Equal((12, 34, 56), result.Time);
        Assert.Equal(Convert.FromHexString("90015098"), result.Value!.Value.ToArray());
        Assert.Equal(Convert.FromHexString("61626320261217123456029001509800000000"), file);
    }

    /// <summary>Public abc vectors and a fixed BCD timestamp cover every declared method and complete file preservation.</summary>
    [Theory]
    [InlineData((byte)0, "checksum32", "6162632026100119401500DAFEFFFF00000000", "DAFEFFFF")]
    [InlineData((byte)1, "crc32", "6162632026100119401501C241243500000000", "C2412435")]
    [InlineData((byte)2, "md5", "61626320261001194015029001509800000000", "90015098")]
    [InlineData((byte)3, "sha1", "6162632026100119401503A9993E3600000000", "A9993E36")]
    [InlineData((byte)4, "sha256", "6162632026100119401504BA7816BF00000000", "BA7816BF")]
    public void MatchingDeclaredFooterReturnsPayloadAndOriginalMethod(byte code, string algorithm, string fileHex, string valueHex)
    {
        byte[] bytes = Convert.FromHexString(fileHex);

        VendorFooterReadResult result = VendorFooterReader.Read(bytes, [3, 6], Methods);

        Assert.True(result.Succeeded);
        Assert.Null(result.Issue);
        Assert.Equal(new ByteRange(0, 3), result.PayloadRange);
        Assert.Equal((code, algorithm), result.Method);
        Assert.Equal((2026, 10, 1), result.Date);
        Assert.Equal((19, 40, 15), result.Time);
        Assert.Equal(Convert.FromHexString(valueHex), result.Value!.Value.ToArray());
        Assert.Equal(Convert.FromHexString("616263"), bytes.AsSpan(0, checked((int)result.PayloadRange!.Value.Length)).ToArray());
        Assert.Equal(Convert.FromHexString(fileHex), bytes);
    }

    /// <summary>A valid format with damaged integrity bytes is refused by stable domain code for each method.</summary>
    [Theory]
    [InlineData("6162632026100119401500DBFEFFFF00000000")]
    [InlineData("6162632026100119401501C341243500000000")]
    [InlineData("61626320261001194015029101509800000000")]
    [InlineData("6162632026100119401503A8993E3600000000")]
    [InlineData("6162632026100119401504BB7816BF00000000")]
    public void FormattedFooterWithWrongValueRefusesPayload(string fileHex)
    {
        byte[] bytes = Convert.FromHexString(fileHex);

        VendorFooterReadResult result = VendorFooterReader.Read(bytes, [3], Methods);

        Assert.False(result.Succeeded);
        Assert.Equal(VendorFooterReader.ValueMismatchIssueCode, result.Issue?.Code);
        Assert.Null(result.PayloadRange);
        Assert.Null(result.Method);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
        Assert.Null(result.Value);
        Assert.Equal(Convert.FromHexString(fileHex), bytes);
    }

    /// <summary>Truncated tails, wrong markers and invalid timestamps pass through without a footer.</summary>
    [Theory]
    [InlineData("616263")]
    [InlineData("6162632026100119401500DAFEFFFF000000")]
    [InlineData("61626320261001194015FFDAFEFFFF00000000")]
    [InlineData("616263FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF")]
    [InlineData("6162632026100119401A00DAFEFFFF00000000")]
    [InlineData("6162632026022919401500DAFEFFFF00000000")]
    [InlineData("6162632026100124401500DAFEFFFF00000000")]
    [InlineData("6162632026100119401500DAFEFFFF00000001")]
    public void BytesWithoutFooterFormatKeepTheEntireFile(string fileHex)
    {
        AssertNoFooter(fileHex, [3]);
    }

    /// <summary>A matching or damaged tail at an undeclared payload length is not recognized or refused.</summary>
    [Theory]
    [InlineData("6162632026100119401500DAFEFFFF00000000")]
    [InlineData("6162632026100119401500DBFEFFFF00000000")]
    public void WrongDeclaredLengthKeepsTheEntireFile(string fileHex)
    {
        AssertNoFooter(fileHex, [4, 6]);
    }

    /// <summary>A method outside the IC declaration does not identify a footer, even if its value is damaged.</summary>
    [Theory]
    [InlineData("6162632026100119401504BA7816BF00000000")]
    [InlineData("6162632026100119401504BB7816BF00000000")]
    public void UndeclaredMethodKeepsTheEntireFile(string fileHex)
    {
        byte[] bytes = Convert.FromHexString(fileHex);

        VendorFooterReadResult result = VendorFooterReader.Read(bytes, [3], new Dictionary<byte, string> { [0] = "checksum32" });

        Assert.True(result.Succeeded);
        Assert.Null(result.Issue);
        Assert.Null(result.Method);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
        Assert.Null(result.Value);
        Assert.Equal(new ByteRange(0, bytes.Length), result.PayloadRange);
        Assert.Equal(Convert.FromHexString(fileHex), bytes);
    }

    private static void AssertNoFooter(string fileHex, IReadOnlyCollection<long> lengths)
    {
        byte[] bytes = Convert.FromHexString(fileHex);

        VendorFooterReadResult result = VendorFooterReader.Read(bytes, lengths, Methods);

        Assert.True(result.Succeeded);
        Assert.Null(result.Issue);
        Assert.Null(result.Method);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
        Assert.Null(result.Value);
        Assert.Equal(new ByteRange(0, bytes.Length), result.PayloadRange);
        Assert.Equal(Convert.FromHexString(fileHex), bytes);
    }
}
