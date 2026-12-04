// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    private static FirmwareMetadataStructureDefinition Definition(Reader source, string definitionId, string localSpace, long length)
    {
        FirmwareMetadataField[] fields = [.. source.List("fields").Select(node => Field(node, localSpace))];
        FirmwareMetadataByteAssertion[] assertions = [.. source.List("asserts").Select(node => Assertion(node, localSpace))];
        FirmwareMetadataFieldRelation[] relations = [.. source.List("relations").Select(Relation)];
        FirmwareTpFlashHeaderDefinition? header = Header(source, localSpace);
        return new FirmwareMetadataStructureDefinition(definitionId, length, fields, assertions, relations, header);
    }

    private static FirmwareMetadataField Field(YamlNode node, string localSpace)
    {
        Reader source = new(node);
        string id = source.String("id");
        if (source.String("kind") != "scalar")
        {
            throw Error(node, IcFileErrorCode.InvalidField, "kind");
        }

        _ = source.Flag("required", false);
        ByteRange range = LocalRange(source.Get("at"), localSpace);
        return ScalarField(source, id, range);
    }

    private static FirmwareMetadataField ScalarField(Reader source, string id, ByteRange range)
    {
        string decoder = source.String("decoder");
        (FirmwareMetadataEncoding encoding, FirmwareMetadataByteOrder? order, int? width) = decoder switch
        {
            "bytes" => (FirmwareMetadataEncoding.Bytes, (FirmwareMetadataByteOrder?)null, (int?)null),
            "printable-ascii" => (FirmwareMetadataEncoding.PrintableAscii, null, null),
            "u8le" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian, 1),
            "u16le" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian, 2),
            "u24le" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian, 3),
            "u32le" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian, 4),
            "u8be" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.BigEndian, 1),
            "u16be" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.BigEndian, 2),
            "u24be" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.BigEndian, 3),
            "u32be" => (FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.BigEndian, 4),
            "i8le" => (FirmwareMetadataEncoding.SignedInteger, FirmwareMetadataByteOrder.LittleEndian, 1),
            "i16le" => (FirmwareMetadataEncoding.SignedInteger, FirmwareMetadataByteOrder.LittleEndian, 2),
            "i32le" => (FirmwareMetadataEncoding.SignedInteger, FirmwareMetadataByteOrder.LittleEndian, 4),
            "i8be" => (FirmwareMetadataEncoding.SignedInteger, FirmwareMetadataByteOrder.BigEndian, 1),
            "i16be" => (FirmwareMetadataEncoding.SignedInteger, FirmwareMetadataByteOrder.BigEndian, 2),
            "i32be" => (FirmwareMetadataEncoding.SignedInteger, FirmwareMetadataByteOrder.BigEndian, 4),
            _ => throw Error(source.Get("decoder"), IcFileErrorCode.InvalidField, "decoder"),
        };
        if (width is { } declaredWidth && range.Length != declaredWidth)
        {
            throw Error(source.Node, IcFileErrorCode.InvalidField, "decoder.width");
        }

        // Explicit encoding, when present, must agree with the decoder contract.
        string? declaredEncoding = source.OptionalString("encoding");
        if (declaredEncoding is not null && declaredEncoding != decoder)
        {
            throw Error(source.Node, IcFileErrorCode.InvalidField, "encoding");
        }

        FirmwareMetadataBitSlice? slice = null;
        YamlNode[] bits = [.. source.List("bits")];
        if (bits.Length > 1)
        {
            throw Error(source.Node, IcFileErrorCode.InvalidField, "bits");
        }

        if (bits.Length == 1)
        {
            Reader bit = new(bits[0]);
            slice = new FirmwareMetadataBitSlice(checked((int)Integer(bit.Get("bit-offset"))),
                checked((int)Integer(bit.Get("bit-length"))));
            bit.Finish();
        }

        string? sourceName = source.OptionalString("source-name");
        source.Finish();
        return new FirmwareMetadataField(id, range.Start, checked((int)range.Length), encoding, order, slice, sourceName);
    }

    private static FirmwareMetadataByteAssertion Assertion(YamlNode node, string localSpace)
    {
        Reader source = new(node);
        ByteRange range = LocalRange(source.Get("at"), localSpace);
        byte[] expected = Convert.FromHexString(source.String("equals"));
        string? mask = source.OptionalString("mask");
        source.Finish();
        return expected.Length != range.Length
            ? throw Error(node, IcFileErrorCode.InvalidField, "asserts.at")
            : mask is null ? FirmwareMetadataByteAssertion.Exact(range.Start, expected) :
            FirmwareMetadataByteAssertion.Masked(range.Start, expected, Convert.FromHexString(mask));
    }

    private static FirmwareMetadataFieldRelation Relation(YamlNode node)
    {
        Reader source = new(node);
        string id = source.String("id");
        string field = source.String("field");
        string other = source.String("other");
        FirmwareMetadataFieldRelationKind kind = source.String("relation") switch
        {
            "bitwise-complement" => FirmwareMetadataFieldRelationKind.BitwiseComplement,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "relation"),
        };
        source.Finish();
        return new FirmwareMetadataFieldRelation(id, kind, field, other);
    }

    private static ByteRange LocalRange(YamlNode node, string localSpace)
    {
        IcEndpoint endpoint = Endpoint(node);
        return endpoint is IcEndpoint.Absolute absolute && absolute.Space == localSpace
            ? absolute.Range
            : throw Error(node, IcFileErrorCode.InvalidField, "structure-relative-space");
    }
}
