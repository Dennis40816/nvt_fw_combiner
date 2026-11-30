// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    private static UserScriptField[] ScriptFields(IcLayout layout, string space, ReadOnlyMemory<byte> bytes)
    {
        List<UserScriptField> fields = [];
        foreach (IcLocatedField field in layout.Fields)
        {
            AppendField(fields, layout, field.Resolved, field.Id, space, bytes, null, null);
        }
        return [.. fields];
    }

    private static void AppendField(List<UserScriptField> fields, IcLayout layout, IcMetadataField field, string name,
        string space, ReadOnlyMemory<byte> bytes, string? parentId, IcAddressedRange? parent)
    {
        IcAddressedRange? location = FieldLocation(layout, field, space, bytes.Length, parentId, parent);
        JsonElement? value = field.Kind == "scalar" && location is not null
            ? ReadScalar(field, location.Range, bytes) : null;
        fields.Add(new UserScriptField(name, location is null ? null : WorkRange(location.Range, bytes.Length), value));
        foreach (IcMetadataField child in field.Fields)
        {
            AppendField(fields, layout, child, name + "." + child.Id, space, bytes, field.Id, location);
        }
    }

    private static IcAddressedRange? FieldLocation(IcLayout layout, IcMetadataField field, string space,
        long length, string? parentId, IcAddressedRange? parent)
    {
        if (field.At is not IcLocator.Range locator) { return null; }
        try
        {
            IcAddressedRange resolved = IcRuleRanges.Resolve(layout, locator.Endpoint);
            IcAddressedRange? location = parent is not null && resolved.Space == parentId
                ? new IcAddressedRange(parent.Space, new ByteRange(checked(parent.Range.Start + resolved.Range.Start), resolved.Range.Length))
                : resolved.Space == space ? resolved : null;
            return location is not null && location.Space == space && location.Range.EndExclusive <= length &&
                (parent is null || resolved.Space != parentId || parent.Range.Contains(location.Range)) ? location : null;
        }
        catch (Exception error) when (error is IcBindingException or ArgumentException or OverflowException)
        {
            // The declared field remains visible with unavailable location/value.
            return null;
        }
    }

    private static JsonElement? ReadScalar(IcMetadataField field, ByteRange range, ReadOnlyMemory<byte> bytes)
    {
        string? decoder = OptionalText(field.Declaration, "decoder");
        FirmwareMetadataEncoding? encoding = decoder switch
        {
            "u8le" or "u16le" or "u32le" or "u8be" or "u16be" or "u32be" => FirmwareMetadataEncoding.UnsignedInteger,
            "i8le" or "i16le" or "i32le" or "i8be" or "i16be" or "i32be" => FirmwareMetadataEncoding.SignedInteger,
            "ascii" or "printable-ascii" => FirmwareMetadataEncoding.PrintableAscii,
            "bytes" => FirmwareMetadataEncoding.Bytes,
            _ => null,
        };
        int? width = decoder switch
        {
            "u8le" or "u8be" or "i8le" or "i8be" => 1,
            "u16le" or "u16be" or "i16le" or "i16be" => 2,
            "u32le" or "u32be" or "i32le" or "i32be" => 4,
            _ => null,
        };
        if (encoding is null || (width is not null && width != range.Length)) { return null; }
        try
        {
            FirmwareMetadataByteOrder? order = encoding is FirmwareMetadataEncoding.UnsignedInteger or FirmwareMetadataEncoding.SignedInteger
                ? decoder!.EndsWith("le", StringComparison.Ordinal) ? FirmwareMetadataByteOrder.LittleEndian : FirmwareMetadataByteOrder.BigEndian
                : null;
            YamlNode[] slices = [.. Items(field.Declaration, "bits")];
            if (slices.Length > 1) { return null; }
            FirmwareMetadataBitSlice? slice = slices.Length == 1 ? new FirmwareMetadataBitSlice(
                checked((int)Integer(Required(slices[0], "bit-offset"))), checked((int)Integer(Required(slices[0], "bit-length")))) : null;
            FirmwareMetadataField reader = new(field.Id, 0, checked((int)range.Length), encoding.Value, order, slice);
            if (!reader.TryDecode(bytes.Span.Slice(checked((int)range.Start), checked((int)range.Length)), out FirmwareMetadataValue? decoded))
            {
                return null;
            }
            using MemoryStream buffer = new();
            using (Utf8JsonWriter writer = new(buffer))
            {
                switch (decoded.Kind)
                {
                    case FirmwareMetadataValueKind.SignedInteger:
                        writer.WriteNumberValue(decoded.SignedIntegerValue!.Value);
                        break;
                    case FirmwareMetadataValueKind.UnsignedInteger:
                        writer.WriteNumberValue(decoded.UnsignedIntegerValue!.Value);
                        break;
                    case FirmwareMetadataValueKind.Text:
                        writer.WriteStringValue(decoded.TextValue);
                        break;
                    case FirmwareMetadataValueKind.Bytes:
                        writer.WriteStringValue(decoded.BytesValue!.Hex);
                        break;
                    default:
                        throw new ArgumentException("Unknown decoded metadata kind.");
                }
            }
            using JsonDocument document = JsonDocument.Parse(buffer.ToArray());
            return document.RootElement.Clone();
        }
        catch (Exception error) when (error is IcBindingException or ArgumentException or OverflowException)
        {
            // Unsupported widths/bit declarations are unavailable values, never fabricated facts.
            return null;
        }
    }
}
