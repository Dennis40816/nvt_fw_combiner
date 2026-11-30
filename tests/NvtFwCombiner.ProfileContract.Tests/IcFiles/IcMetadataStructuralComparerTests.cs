// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Proves the complete-value comparison detects changes in every metadata property class.</summary>
public sealed class IcMetadataStructuralComparerTests
{
    /// <summary>Changing a valid Domain value in any property class produces its first differing path.</summary>
    [Theory]
    [InlineData("StructureId")]
    [InlineData("ArtifactBindingId")]
    [InlineData("DefinitionId")]
    [InlineData("LengthBytes")]
    [InlineData("FieldId")]
    [InlineData("Range")]
    [InlineData("WidthBytes")]
    [InlineData("Encoding")]
    [InlineData("ByteOrder")]
    [InlineData("SourceName")]
    [InlineData("BitSlice")]
    [InlineData("AssertionRange")]
    [InlineData("ExpectedBytes")]
    [InlineData("MaskBytes")]
    [InlineData("RelationId")]
    [InlineData("RelatedFieldId")]
    [InlineData("StructureKind")]
    [InlineData("Span")]
    [InlineData("Subject")]
    [InlineData("Role")]
    [InlineData("LogicalIndex")]
    [InlineData("StoredAddress")]
    [InlineData("Series")]
    [InlineData("Applicability")]
    [InlineData("Group")]
    [InlineData("AllowedResultRegionId")]
    [InlineData("MarkerBytes")]
    [InlineData("SearchRange")]
    [InlineData("ResultOffset")]
    [InlineData("Selection")]
    public void EachPropertyClassHasAnExecutableNegativeCase(string property)
    {
        FirmwareMetadataStructure expected = Structure(string.Empty);
        FirmwareMetadataStructure changed = Structure(property);

        string? difference = IcMetadataStructuralComparer.FirstDifference(expected, changed);

        Assert.NotNull(difference);
        Assert.Contains(": ", difference, StringComparison.Ordinal);
        Assert.Contains(IcMetadataStructuralComparer.Differences(expected, changed),
            path => path.StartsWith(ExpectedPath(property), StringComparison.Ordinal));
    }

    /// <summary>Two independently constructed equal values compare equal without reference identity.</summary>
    [Fact]
    public void EqualDefinitionsCompareByEveryValue()
    {
        Assert.Null(IcMetadataStructuralComparer.FirstDifference(Structure(string.Empty), Structure(string.Empty)));
    }

    /// <summary>A literal diagnostic marker is still a value and cannot compare equal to null.</summary>
    [Fact]
    public void NullAndLiteralSourceNameAreDifferentValues()
    {
        Assert.NotNull(IcMetadataStructuralComparer.FirstDifference(Structure(string.Empty), Structure("SourceNameLiteral")));
    }

    /// <summary>Different lists with the same comma-joined text remain structurally different.</summary>
    [Fact]
    public void GroupMembersCannotCollideThroughDelimitedRendering()
    {
        Assert.NotNull(IcMetadataStructuralComparer.FirstDifference(GroupMembers(false), GroupMembers(true)));
    }

    /// <summary>Absolute, relative and selected locator details also participate in the comparison.</summary>
    [Theory]
    [InlineData("absolute")]
    [InlineData("relative")]
    [InlineData("selected")]
    [InlineData("selected-prerequisite")]
    [InlineData("selected-interval")]
    [InlineData("selected-offset")]
    [InlineData("address-space")]
    public void EveryLocatorShapeHasAnExecutableNegativeCase(string kind)
    {
        FirmwareMetadataStructure basis = Structure(string.Empty);
        FirmwareMetadataStructure expected = new("meta", "input", basis.Definition, Locator(kind, false));
        FirmwareMetadataStructure changed = new("meta", "input", basis.Definition, Locator(kind, true));

        Assert.NotNull(IcMetadataStructuralComparer.FirstDifference(expected, changed));
        string path = kind switch
        {
            "absolute" => "Locator.Range.Range.Start:",
            "relative" => "Locator.RegionId:",
            "selected-prerequisite" => "Locator.PrerequisiteStructureId:",
            "selected-interval" => "Locator.Branches[0].MaximumValue:",
            "selected-offset" => "Locator.ResultOffset:",
            "address-space" => "Locator.Range.AddressSpaceId:",
            _ => "Locator.Branches[0].AnchorRange.Range.Start:",
        };
        Assert.Contains(IcMetadataStructuralComparer.Differences(expected, changed),
            difference => difference.StartsWith(path, StringComparison.Ordinal));
    }

    private static string ExpectedPath(string property)
    {
        string path = property switch
        {
            "StructureId" => "StructureId",
            "ArtifactBindingId" => "ArtifactBindingId",
            "DefinitionId" => "Definition.DefinitionId",
            "LengthBytes" => "Definition.LengthBytes",
            "FieldId" => "Definition.Fields[first].FieldId",
            "Range" => "Definition.Fields[address].Range.Start",
            "WidthBytes" => "Definition.Fields[first].WidthBytes",
            "Encoding" => "Definition.Fields[address].Encoding",
            "ByteOrder" => "Definition.Fields[first].ByteOrder",
            "SourceName" => "Definition.Fields[first].SourceName",
            "BitSlice" => "Definition.Fields[bits].BitSlice.LeastSignificantBit",
            "AssertionRange" => "Definition.Assertions[0].Range.Start",
            "ExpectedBytes" => "Definition.Assertions[0].ExpectedBytes",
            "MaskBytes" => "Definition.Assertions[0].MaskBytes",
            "RelationId" => "Definition.Relations[complement].RelationId",
            "RelatedFieldId" => "Definition.Relations[complement].RelatedFieldId",
            "StructureKind" => "Definition.StructureKind",
            "Span" => "Header.Spans[whole].Range.Length",
            "Subject" => "Header.FieldSemantics[first].Subject",
            "Role" => "Header.FieldSemantics[first].Role",
            "LogicalIndex" => "Header.FieldSemantics[bits].LogicalIndex",
            "StoredAddress" => "Header.FieldSemantics[address].StoredAddress.AddressSpaceId",
            "Series" => "Header.FieldSeries[crc-series].Members[0].FieldId",
            "Applicability" => "Header.FieldSeries[crc-series].Applicability[1].ChipCount",
            "Group" => "Header.FieldGroups[all].FieldIds[0]",
            "AllowedResultRegionId" => "Locator.AllowedResultRegionId",
            "MarkerBytes" => "Locator.MarkerBytes",
            "SearchRange" => "Locator.SearchRange.Range.Start",
            "ResultOffset" => "Locator.ResultOffset",
            "Selection" => "Locator.Selection.Kind",
            _ => throw new ArgumentOutOfRangeException(nameof(property)),
        };
        return $"{path}: ";
    }

    private static FirmwareMetadataStructure Structure(string change)
    {
        string firstId = change == "FieldId" ? "renamed" : "first";
        int width = change == "WidthBytes" ? 1 : 2;
        FirmwareMetadataField[] fields =
        [
            new FirmwareMetadataField(firstId, 0, width, FirmwareMetadataEncoding.UnsignedInteger,
                change == "ByteOrder" ? FirmwareMetadataByteOrder.BigEndian : FirmwareMetadataByteOrder.LittleEndian,
                sourceName: change == "SourceNameLiteral" ? "<null>" : change == "SourceName" ? "retained" : null),
            new FirmwareMetadataField("second", 2, width, FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian),
            new FirmwareMetadataField("bits", 4, 1, FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian,
                new FirmwareMetadataBitSlice(change == "BitSlice" ? 2 : 1, 3)),
            new FirmwareMetadataField("address", change == "Range" ? 6 : 5, 2,
                change == "Encoding" ? FirmwareMetadataEncoding.SignedInteger : FirmwareMetadataEncoding.UnsignedInteger,
                FirmwareMetadataByteOrder.LittleEndian),
        ];
        FirmwareMetadataFieldRelation relation = new(change == "RelationId" ? "other" : "complement",
            FirmwareMetadataFieldRelationKind.BitwiseComplement,
            change == "RelatedFieldId" ? "second" : firstId,
            change == "RelatedFieldId" ? firstId : "second");
        FirmwareTpFlashHeaderDefinition? header = change == "StructureKind" ? null : new FirmwareTpFlashHeaderDefinition(
            [new FirmwareMetadataNamedSpan("whole", new ByteRange(0, change == "Span" ? 15 : 16))],
            [
                new FirmwareTpFlashHeaderFieldSemantics(firstId, "whole",
                    change == "Subject" ? TpFlashHeaderFieldSubject.Ilm : TpFlashHeaderFieldSubject.Header,
                    change == "Role" ? TpFlashHeaderFieldRole.IntegrityValue : TpFlashHeaderFieldRole.Option,
                    change == "Series" ? null : 0),
                new FirmwareTpFlashHeaderFieldSemantics("second", "whole", TpFlashHeaderFieldSubject.Header, TpFlashHeaderFieldRole.Option,
                    change == "Series" ? 0 : null),
                new FirmwareTpFlashHeaderFieldSemantics("bits", "whole", TpFlashHeaderFieldSubject.Header, TpFlashHeaderFieldRole.Option,
                    change == "LogicalIndex" ? 2 : null),
                new FirmwareTpFlashHeaderFieldSemantics("address", "whole", TpFlashHeaderFieldSubject.Ilm, TpFlashHeaderFieldRole.DestinationAddress,
                    storedAddress: new FirmwareTpFlashHeaderStoredAddressSemantics(change == "StoredAddress" ? "other-sram" : "sram",
                        TpFlashHeaderStoredAddressBasis.Absolute)),
            ],
            [new FirmwareMetadataFieldSeries("crc-series",
                [new FirmwareMetadataFieldSeriesMember(0, change == "Series" ? "second" : firstId)],
                [new FirmwareMetadataFieldSeriesApplicability(change == "Applicability" ? 2 : 1, [0])])],
            [new FirmwareMetadataFieldGroup("all", [change == "Group" ? "address" : "bits"], ["crc-series"])]);
        FirmwareMetadataStructureDefinition definition = new(change == "DefinitionId" ? "other" : "meta",
            change == "LengthBytes" ? 17 : 16, fields,
            [FirmwareMetadataByteAssertion.Masked(change == "AssertionRange" ? 11 : 10,
                [change == "ExpectedBytes" ? (byte)0x0B : (byte)0x0A],
                [change == "MaskBytes" ? (byte)0x1F : (byte)0x0F])], [relation], header);
        FirmwareMarkerSelection selection = change == "Selection" ? new FirmwareTerminalMarkerSelection(FirmwareMarkerTerminal.HighestAddress, 2) :
            new FirmwareUniqueMarkerSelection();
        return new FirmwareMetadataStructure(change == "StructureId" ? "other" : "meta", change == "ArtifactBindingId" ? "other" : "input", definition,
            new FirmwareMarkerRelativeLocator(new FirmwareAddressedRange("flash", new ByteRange(change == "SearchRange" ? 1 : 0, 64)),
                [change == "MarkerBytes" ? (byte)0xBB : (byte)0xAA], selection, change == "ResultOffset" ? 1 : 0,
                change == "AllowedResultRegionId" ? "other-image" : "image"));
    }

    private static FirmwareMetadataLocator Locator(string kind, bool changed)
    {
        return kind switch
        {
            "absolute" => new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange("flash", new ByteRange(changed ? 1 : 0, 16)), "image"),
            "address-space" => new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange(changed ? "other" : "flash", new ByteRange(0, 16)), "image"),
            "relative" => new FirmwareRegionRelativeLocator(changed ? "other" : "image", changed ? 1 : 0, "image"),
            _ => new FirmwareMetadataFieldSelectedLocator(kind == "selected-prerequisite" && changed ? "other" : "prerequisite", "count",
                [new FirmwareMetadataFieldSelectedBranch(1, kind == "selected-interval" && changed ? 3UL : 2UL,
                    new FirmwareAddressedRange("flash", new ByteRange(kind == "selected" && changed ? 1 : 0, 32)))],
                kind == "selected-offset" && changed ? 1 : 0, "image"),
        };
    }

    private static FirmwareMetadataStructure GroupMembers(bool changed)
    {
        string[] ids = ["a", "a,b", "b,c", "c"];
        FirmwareMetadataField[] fields = [.. ids.Select(static (id, index) => new FirmwareMetadataField(id, index, 1,
            FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian))];
        FirmwareTpFlashHeaderDefinition header = new(
            [new FirmwareMetadataNamedSpan("whole", new ByteRange(0, 4))],
            ids.Select(static id => new FirmwareTpFlashHeaderFieldSemantics(id, "whole", TpFlashHeaderFieldSubject.Header, TpFlashHeaderFieldRole.Option)),
            [], [new FirmwareMetadataFieldGroup("group", changed ? ["a", "b,c"] : ["a,b", "c"], [])]);
        return new FirmwareMetadataStructure("meta", "input", 4,
            new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange("flash", new ByteRange(0, 4)), "image"), fields, [], [], header);
    }
}
