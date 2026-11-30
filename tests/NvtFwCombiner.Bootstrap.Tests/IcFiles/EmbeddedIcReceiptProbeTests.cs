// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the receipt-only executable entry before normal catalog creation.</summary>
public sealed class EmbeddedIcReceiptProbeTests
{
    /// <summary>The existing executable entry returns the complete admitted receipt identity.</summary>
    [Fact]
    public void ExistingHeadlessEntryReturnsExactEmbeddedReceiptIdentity()
    {
        BuiltInIcTreeCaptureResult result = BuiltInIcTreeSource.Instance.Capture();
        Assert.Null(result.Refusal);
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(result.Capture);
        using StringWriter output = new(CultureInfo.InvariantCulture);

        bool handled = CompositionHostServices.TryHandleProfileCatalogProbe(
            ["--embedded-ic-receipt-probe-v1"], output, out int exitCode);

        Assert.True(handled);
        Assert.Equal(0, exitCode);
        Assert.Equal($$"""{"schemaVersion":"nfc-ic-receipt-v1","receiptSha256":"{{capture.ReceiptSha256}}","fileCount":{{capture.Identity.FileCount}},"loaderSemanticVersion":"{{BuiltInIcTreeSource.LoaderSemanticVersion}}","refusalCode":null}""" + Environment.NewLine,
            output.ToString());
    }

    /// <summary>An extra argument never starts catalog loading or prints a success response.</summary>
    [Fact]
    public void ExtraProbeArgumentFailsClosed()
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);

        bool handled = CompositionHostServices.TryHandleProfileCatalogProbe(
            ["--embedded-ic-receipt-probe-v1", "extra"], output, out int exitCode);

        Assert.True(handled);
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, output.ToString());
    }

    /// <summary>A capture refusal exposes no successful digest or resource count.</summary>
    [Fact]
    public void FailedCaptureReturnsTypedRefusalAndNonzeroExitCode()
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);

        bool handled = CompositionHostServices.WriteEmbeddedIcReceiptProbe(output,
            static () => new BuiltInIcTreeCaptureResult(null,
                new BuiltInIcTreeRefusal(BuiltInIcTreeRefusalCode.HashMismatch, "synthetic.yaml")), out int exitCode);

        Assert.True(handled);
        Assert.Equal(1, exitCode);
        Assert.Equal($$"""{"schemaVersion":"nfc-ic-receipt-v1","receiptSha256":null,"fileCount":null,"loaderSemanticVersion":"{{BuiltInIcTreeSource.LoaderSemanticVersion}}","refusalCode":"HashMismatch"}""" + Environment.NewLine,
            output.ToString());
    }
}
