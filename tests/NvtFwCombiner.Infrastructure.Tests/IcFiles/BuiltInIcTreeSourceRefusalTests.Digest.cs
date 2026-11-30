// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Rejects false tree identities and unsupported loader semantic versions.</summary>
public sealed partial class BuiltInIcTreeSourceRefusalTests
{
    /// <summary>A correctly formatted false digest is refused with the receipt and computed identities.</summary>
    [Theory]
    [InlineData('0')]
    [InlineData('f')]
    public void WellFormedWrongTreeDigestFailsWithExpectedAndActual(char digit)
    {
        IcTreeResourceFixture fixture = new();
        string actual = IcTreeResourceFixture.Success(fixture.Source().Capture()).Identity.TreeDigest;
        string expected = new(digit, 64);
        fixture.EditReceipt(receipt => receipt["TreeDigest"] = expected);

        BuiltInIcTreeCaptureResult result = fixture.Source().Capture();

        Assert.Null(result.Capture);
        Assert.Equal(new BuiltInIcTreeRefusal(BuiltInIcTreeRefusalCode.TreeDigestMismatch,
            BuiltInIcTreeSource.ReceiptName, expected, actual), result.Refusal);
    }

    /// <summary>Older, newer and unknown nonempty loader versions cannot enter the implemented loader.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("2")]
    [InlineData("unsupported-loader-version")]
    public void UnsupportedLoaderVersionFailsWithExpectedAndActual(string version)
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(receipt => receipt["LoaderSemanticVersion"] = version);

        BuiltInIcTreeCaptureResult result = fixture.Source().Capture();

        Assert.Null(result.Capture);
        Assert.Equal(new BuiltInIcTreeRefusal(BuiltInIcTreeRefusalCode.UnsupportedLoaderVersion,
            BuiltInIcTreeSource.ReceiptName, BuiltInIcTreeSource.LoaderSemanticVersion, version), result.Refusal);
        Assert.Equal(1, fixture.ReadCount);
        Assert.Equal(0, fixture.EnumerationCount);
    }

    /// <summary>A missing or malformed loader version has no supported default.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("1\n")]
    [InlineData("1\r")]
    public void MalformedLoaderVersionFailsClosed(string? version)
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(receipt => receipt["LoaderSemanticVersion"] = version);

        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>Receipts from before the explicit loader version field fail closed.</summary>
    [Fact]
    public void MissingLoaderVersionFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt => _ = receipt.Remove("LoaderSemanticVersion"));

        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }
}
