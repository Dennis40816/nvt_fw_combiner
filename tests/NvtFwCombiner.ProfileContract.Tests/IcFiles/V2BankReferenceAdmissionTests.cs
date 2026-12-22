// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks shared bank admission exception compatibility and exact captured slices.</summary>
public sealed class V2BankReferenceAdmissionTests
{
    /// <summary>A missing canonical source region stays within the adapter's ArgumentException refusal boundary.</summary>
    [Fact]
    public void MissingFirmwareConfigRegionUsesBankShapeRefusal()
    {
        FirmwareArtifactPayload reference = new("reference", new byte[8]);

        ArgumentException error = Assert.Throws<ArgumentException>(() => BankReferenceAdmission.ValidateBankNativeInputs(
            0, new Dictionary<string, ByteRange>(), reference, new ByteRange(0, 4), 4, 4, 1));

        Assert.Equal("Canonical FWConfig source envelope or selected topology is invalid.", error.Message);
    }

    /// <summary>A captured slice beyond the reference retains the trunk's range exception type.</summary>
    [Fact]
    public void CapturedSliceOutsideReferenceThrowsArgumentOutOfRange()
    {
        FirmwareArtifactPayload reference = new("reference", new byte[8]);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            BankReferenceAdmission.CaptureBankReference(reference, new ByteRange(4, 5), 5, "bank"));
    }

    /// <summary>Capturing a valid prefix retains its exact bytes and binding identity.</summary>
    [Fact]
    public void CapturedBankPrefixRetainsExactBytes()
    {
        FirmwareArtifactPayload reference = new("reference", [1, 2, 3, 4, 5, 6]);

        FirmwareArtifactPayload bank = BankReferenceAdmission.CaptureBankReference(reference, new ByteRange(2, 4), 2, "bank");

        Assert.Equal("bank", bank.ArtifactId);
        Assert.Equal<byte>([3, 4], bank.Bytes.ToArray());
    }
}
