// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Fixed synthetic bytes pin which part of a captured Base is payload.</summary>
public sealed class CapturedBaseTests
{
    private static readonly IReadOnlyDictionary<byte, string> Methods = new Dictionary<byte, string> { [1] = "crc32" };
    private static readonly VendorFooterIntent Intent = new("vendor", "capability", "crc32");

    /// <summary>A recognized footer is cut from the payload while the complete capture stays whole.</summary>
    [Fact]
    public void RecognizedFooterIsNotPayload()
    {
        byte[] file = Convert.FromHexString("6162632026100119401501C241243500000000");

        CapturedBase captured = CapturedBase.From(file, (VendorFooterReader.Read(file, [3], Methods), Intent));

        Assert.Null(captured.Issue);
        Assert.Equal((new ByteRange(0, 3), Intent), captured.Footer);
        Assert.Equal("abc"u8.ToArray(), captured.Payload.ToArray());
        Assert.Equal(file, captured.CompleteBytes.ToArray());
    }

    /// <summary>A file with no declared footer is payload from end to end.</summary>
    [Fact]
    public void FileWithoutFooterIsAllPayload()
    {
        byte[] file = Convert.FromHexString("6162632026100119401501C241243500000000");

        CapturedBase captured = CapturedBase.From(file, (VendorFooterReader.Read(file, [], Methods), null));

        Assert.Null(captured.Issue);
        Assert.Null(captured.Footer);
        Assert.Equal(file, captured.Payload.ToArray());
    }

    /// <summary>The slot inspection gets the payload length of the captured Base, for the Base slot only.</summary>
    [Fact]
    public void BaseFooterCarriesThePayloadLength()
    {
        byte[] file = Convert.FromHexString("6162632026100119401501C241243500000000");
        var inspection = new CtrlRamBaseInspection(CtrlRamBaseKind.StandardTp, null, [], [], default,
            FileStamp.FromBytes(file), vendorFooter: (new ByteRange(0, 3), Intent));

        Assert.Equal(3, inspection.FooterFor(CompositionAddressSpaceIds.ReferenceBase)?.PayloadLength);
        Assert.Null(inspection.FooterFor(CompositionAddressSpaceIds.TpAInput));
    }

    /// <summary>A refused footer reports its issue and removes nothing.</summary>
    [Fact]
    public void RefusedFooterRemovesNothing()
    {
        byte[] file = Convert.FromHexString("6162632026100119401501C341243500000000");

        CapturedBase captured = CapturedBase.From(file, (VendorFooterReader.Read(file, [3], Methods), Intent));

        Assert.Equal(VendorFooterReader.ValueMismatchIssueCode, captured.Issue?.Code);
        Assert.Null(captured.Footer);
        Assert.Equal(file, captured.Payload.ToArray());
    }
}
