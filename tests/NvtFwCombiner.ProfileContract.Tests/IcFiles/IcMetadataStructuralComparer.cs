// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

// Explicit value traversal, including internal typed contracts through friend
// access. No reflection, private state, or decoding implementation is copied.
internal static class IcMetadataStructuralComparer
{
    internal static string? FirstDifference(FirmwareMetadataStructure expected, FirmwareMetadataStructure actual)
    {
        return Differences(expected, actual).FirstOrDefault();
    }

    internal static string[] Differences(FirmwareMetadataStructure expected, FirmwareMetadataStructure actual)
    {
        SortedDictionary<string, string?> left = Snapshot(expected);
        SortedDictionary<string, string?> right = Snapshot(actual);
        return [.. left.Keys.Union(right.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Where(path => !left.ContainsKey(path) || !right.ContainsKey(path) || left.GetValueOrDefault(path) != right.GetValueOrDefault(path))
            .Select(path => $"{path}: {Display(left, path)} != {Display(right, path)}")];
    }

    internal static SortedDictionary<string, string?> Snapshot(FirmwareMetadataStructure structure)
    {
        SortedDictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["StructureId"] = structure.StructureId,
            ["ArtifactBindingId"] = structure.ArtifactBindingId,
            ["Definition.DefinitionId"] = structure.Definition.DefinitionId,
            ["Definition.LengthBytes"] = Number(structure.LengthBytes),
            ["Definition.StructureKind"] = structure.Definition.StructureKind.ToString(),
            ["Definition.Fields.Count"] = Number(structure.Fields.Count),
            ["Definition.Assertions.Count"] = Number(structure.Definition.Assertions.Count),
            ["Definition.Relations.Count"] = Number(structure.Relations.Count),
        };
        foreach (FirmwareMetadataField field in structure.Fields)
        {
            string path = $"Definition.Fields[{field.FieldId}]";
            values[$"{path}.FieldId"] = field.FieldId;
            Range(values, $"{path}.Range", field.Range);
            values[$"{path}.WidthBytes"] = Number(field.WidthBytes);
            values[$"{path}.Encoding"] = field.Encoding.ToString();
            values[$"{path}.ByteOrder"] = field.ByteOrder?.ToString() ?? "<null>";
            values[$"{path}.SourceName"] = field.SourceName;
            values[$"{path}.ValueKind"] = field.ValueKind.ToString();
            values[$"{path}.EffectiveBitCount"] = field.EffectiveBitCount?.ToString(CultureInfo.InvariantCulture) ?? "<null>";
            values[$"{path}.BitSlice"] = field.BitSlice is null ? "<null>" : "value";
            if (field.BitSlice is { } slice)
            {
                values[$"{path}.BitSlice.LeastSignificantBit"] = Number(slice.LeastSignificantBit);
                values[$"{path}.BitSlice.BitCount"] = Number(slice.BitCount);
                values[$"{path}.BitSlice.EndExclusive"] = Number(slice.EndExclusive);
            }
        }

        for (int index = 0; index < structure.Definition.Assertions.Count; index++)
        {
            FirmwareMetadataByteAssertion assertion = structure.Definition.Assertions[index];
            string path = $"Definition.Assertions[{index}]";
            Range(values, $"{path}.Range", assertion.Range);
            values[$"{path}.ExpectedBytes"] = assertion.ExpectedBytes.Hex;
            values[$"{path}.MaskBytes"] = assertion.MaskBytes.Hex;
        }

        foreach (FirmwareMetadataFieldRelation relation in structure.Relations)
        {
            string path = $"Definition.Relations[{relation.RelationId}]";
            values[$"{path}.RelationId"] = relation.RelationId;
            values[$"{path}.Kind"] = relation.Kind.ToString();
            values[$"{path}.SourceFieldId"] = relation.SourceFieldId;
            values[$"{path}.RelatedFieldId"] = relation.RelatedFieldId;
        }

        Header(values, structure.Definition.TypedDefinition);
        Locator(values, structure.Locator);
        return values;
    }

    private static void Header(SortedDictionary<string, string?> values, FirmwareMetadataTypedDefinition? definition)
    {
        values["Definition.TypedDefinition"] = definition?.StructureKind.ToString() ?? "<null>";
        if (definition is not FirmwareTpFlashHeaderDefinition header)
        {
            return;
        }

        values["Header.Spans.Count"] = Number(header.Spans.Count);
        values["Header.FieldSemantics.Count"] = Number(header.FieldSemantics.Count);
        values["Header.FieldSeries.Count"] = Number(header.FieldSeries.Count);
        values["Header.FieldGroups.Count"] = Number(header.FieldGroups.Count);
        foreach (FirmwareMetadataNamedSpan span in header.Spans)
        {
            string path = $"Header.Spans[{span.SpanId}]";
            values[$"{path}.SpanId"] = span.SpanId;
            Range(values, $"{path}.Range", span.Range);
        }

        foreach (FirmwareTpFlashHeaderFieldSemantics semantics in header.FieldSemantics)
        {
            string path = $"Header.FieldSemantics[{semantics.FieldId}]";
            values[$"{path}.FieldId"] = semantics.FieldId;
            values[$"{path}.SpanId"] = semantics.SpanId;
            values[$"{path}.Subject"] = semantics.Subject.ToString();
            values[$"{path}.Role"] = semantics.Role.ToString();
            values[$"{path}.LogicalIndex"] = semantics.LogicalIndex?.ToString(CultureInfo.InvariantCulture) ?? "<null>";
            values[$"{path}.StoredAddress"] = semantics.StoredAddress is null ? "<null>" : "value";
            if (semantics.StoredAddress is { } address)
            {
                values[$"{path}.StoredAddress.AddressSpaceId"] = address.AddressSpaceId;
                values[$"{path}.StoredAddress.Basis"] = address.Basis.ToString();
            }
        }

        foreach (FirmwareMetadataFieldSeries series in header.FieldSeries)
        {
            string path = $"Header.FieldSeries[{series.SeriesId}]";
            values[$"{path}.SeriesId"] = series.SeriesId;
            values[$"{path}.Members.Count"] = Number(series.Members.Count);
            foreach (FirmwareMetadataFieldSeriesMember member in series.Members)
            {
                values[$"{path}.Members[{member.Index}].FieldId"] = member.FieldId;
                values[$"{path}.Members[{member.Index}].Index"] = Number(member.Index);
            }

            values[$"{path}.Applicability.Count"] = Number(series.Applicability.Count);
            foreach (FirmwareMetadataFieldSeriesApplicability row in series.Applicability)
            {
                values[$"{path}.Applicability[{row.ChipCount}].ChipCount"] = Number(row.ChipCount);
                values[$"{path}.Applicability[{row.ChipCount}].ActiveIndices"] = string.Join(",", row.ActiveIndices);
            }
        }

        foreach (FirmwareMetadataFieldGroup group in header.FieldGroups)
        {
            string path = $"Header.FieldGroups[{group.GroupId}]";
            values[$"{path}.GroupId"] = group.GroupId;
            Sequence(values, $"{path}.FieldIds", group.FieldIds);
            Sequence(values, $"{path}.SeriesIds", group.SeriesIds);
        }
    }

    private static void Locator(SortedDictionary<string, string?> values, FirmwareMetadataLocator locator)
    {
        values["Locator.Kind"] = locator.Kind.ToString();
        values["Locator.AllowedResultRegionId"] = locator.AllowedResultRegionId;
        switch (locator)
        {
            case FirmwareAbsoluteRangeLocator absolute:
                Addressed(values, "Locator.Range", absolute.Range);
                break;
            case FirmwareRegionRelativeLocator relative:
                values["Locator.RegionId"] = relative.RegionId;
                values["Locator.Offset"] = Number(relative.Offset);
                break;
            case FirmwareMarkerRelativeLocator marker:
                Addressed(values, "Locator.SearchRange", marker.SearchRange);
                values["Locator.MarkerBytes"] = marker.MarkerBytes.Hex;
                values["Locator.ResultOffset"] = Number(marker.ResultOffset);
                values["Locator.Selection.Kind"] = marker.Selection.Kind.ToString();
                if (marker.Selection is FirmwareTerminalMarkerSelection terminal)
                {
                    values["Locator.Selection.Terminal"] = terminal.Terminal.ToString();
                    values["Locator.Selection.ExpectedMatchCount"] = Number(terminal.ExpectedMatchCount);
                }

                break;
            case FirmwareMetadataFieldSelectedLocator selected:
                values["Locator.PrerequisiteStructureId"] = selected.PrerequisiteStructureId;
                values["Locator.PrerequisiteFieldId"] = selected.PrerequisiteFieldId;
                values["Locator.ResultOffset"] = Number(selected.ResultOffset);
                values["Locator.Branches.Count"] = Number(selected.Branches.Count);
                for (int index = 0; index < selected.Branches.Count; index++)
                {
                    FirmwareMetadataFieldSelectedBranch branch = selected.Branches[index];
                    string path = $"Locator.Branches[{index}]";
                    values[$"{path}.MinimumValue"] = branch.MinimumValue.ToString(CultureInfo.InvariantCulture);
                    values[$"{path}.MaximumValue"] = branch.MaximumValue.ToString(CultureInfo.InvariantCulture);
                    Addressed(values, $"{path}.AnchorRange", branch.AnchorRange);
                }

                break;
            default:
                throw new InvalidOperationException("Uncompared metadata locator.");
        }
    }

    private static void Addressed(SortedDictionary<string, string?> values, string path, FirmwareAddressedRange addressed)
    {
        values[$"{path}.AddressSpaceId"] = addressed.AddressSpaceId;
        Range(values, $"{path}.Range", addressed.Range);
    }

    private static void Range(SortedDictionary<string, string?> values, string path, ByteRange range)
    {
        values[$"{path}.Start"] = Number(range.Start);
        values[$"{path}.Length"] = Number(range.Length);
        values[$"{path}.EndExclusive"] = Number(range.EndExclusive);
    }

    private static void Sequence(SortedDictionary<string, string?> values, string path, IReadOnlyList<string> items)
    {
        values[$"{path}.Count"] = Number(items.Count);
        for (int index = 0; index < items.Count; index++)
        {
            values[$"{path}[{index}]"] = items[index];
        }
    }

    private static string Display(SortedDictionary<string, string?> values, string path)
    {
        return !values.TryGetValue(path, out string? value) ? "<absent>"
            : value is null ? "<null>" : value is "<null>" or "<absent>" ? $"\"{value}\"" : value;
    }

    private static string Number(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
