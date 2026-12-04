// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the declared B Header with the effective V2 A-plus-delta read contract.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{
    /// <summary>A four-byte move remains visible with the same size, definition and containment.</summary>
    [Fact]
    public void ReferenceBaseComparisonDetectsMovedDeclaredBHeader()
    {
        const string file = "ic/nt51929.yaml";
        const string layoutId = "nt51929-ab-merge-512k-ab-replace-ic-count2";
        const string headerId = "type-ab-tpb-tp-flash-header";
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLocatedField header = Assert.Single(original.Fields, static field => field.Id == headerId);
        IcLocator.Range locator = Assert.IsType<IcLocator.Range>(header.Resolved.At);
        IcEndpoint.Absolute endpoint = Assert.IsType<IcEndpoint.Absolute>(locator.Endpoint);
        ByteRange movedRange = new(0x47104, 0x100);
        IcLocatedField moved = MovedHeader(header, movedRange, Assert.IsType<string>(locator.Within));
        IcLayout changed = original with { Fields = original.Fields.Replace(header, moved) };
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, changed);

        string[] differences = Measure(changed, expected, projection);

        Assert.Equal(new ByteRange(0x47100, 0x100), endpoint.Range);
        Assert.Equal(endpoint.Range.Length, movedRange.Length);
        Assert.Equal(header.DefinitionId, moved.DefinitionId);
        Assert.Equal(locator.Within, Assert.IsType<IcLocator.Range>(moved.Resolved.At).Within);
        Assert.True(changed.Regions["tpb-code"].Range.Contains(movedRange));
        Assert.Equal<IcFileError>(IcMetadataProjector.Project(original).Errors, projection.Errors);
        string[] expectedDifferences =
        [
            .. IcMetadataComparisonInventory.Expected(16),
            $"Structures[{headerId}].Locator.Range.Range.EndExclusive: 291328 != 291332",
            $"Structures[{headerId}].Locator.Range.Range.Start: 291072 != 291076",
        ];
        Assert.Equal(expectedDifferences, differences);
    }

    /// <summary>
    /// Another candidate for the IC bank header selector cannot hide behind the two known ids,
    /// also when metadata membership leaves it out.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferenceBaseComparisonDetectsAnExtraHeaderCandidate(bool outsideMembership)
    {
        const string file = "ic/nt51929.yaml";
        const string layoutId = "nt51929-ab-merge-512k-ab-replace-ic-count2";
        const string extraId = "extra-b-header";
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLocatedField header = Assert.Single(original.Fields, static field => field.Id == "type-ab-tpb-tp-flash-header");
        IcLayout changed = original with
        {
            Fields = original.Fields.Add(CopiedHeader(header, extraId)),
            MetadataMembership = outsideMembership
                ? [.. original.Fields.Select(static field => field.Id)]
                : original.MetadataMembership,
        };
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, changed);

        string[] differences = Measure(changed, expected, projection);

        string[] expectedDifferences =
        [
            .. IcMetadataComparisonInventory.Expected(16),
            $"Structures[{extraId}]: <absent> != <present>",
        ];
        Assert.Equal(expectedDifferences.Order(StringComparer.Ordinal), differences.Order(StringComparer.Ordinal));
    }

    /// <summary>A header with another definition id is not a selector candidate, so it adds no difference.</summary>
    [Fact]
    public void ReferenceBaseComparisonIgnoresAnUnreadHeaderOfAnotherDefinition()
    {
        const string file = "ic/nt51929.yaml";
        const string layoutId = "nt51929-ab-merge-512k-ab-replace-ic-count2";
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLocatedField header = Assert.Single(original.Fields, static field => field.Id == "type-ab-tpb-tp-flash-header");
        IcLayout changed = original with
        {
            Fields = original.Fields.Add(CopiedHeader(header, "extra-unused-header") with
            {
                DefinitionId = "unused-header-definition",
            }),
            MetadataMembership = [.. original.Fields.Select(static field => field.Id)],
        };
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, changed);

        string[] differences = Measure(changed, expected, projection);

        Assert.Equal(
            IcMetadataComparisonInventory.Expected(16).Order(StringComparer.Ordinal),
            differences.Order(StringComparer.Ordinal));
    }

    /// <summary>A header that crosses the bank boundary lies in no bank, so the selector cannot pick it.</summary>
    [Fact]
    public void ReferenceBaseComparisonIgnoresAnUnreadHeaderAcrossBanks()
    {
        const string file = "ic/nt51929.yaml";
        const string layoutId = "nt51929-ab-merge-512k-ab-replace-ic-count2";
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLocatedField header = Assert.Single(original.Fields, static field => field.Id == "type-ab-tpb-tp-flash-header");
        IcLocatedField across = MovedHeader(CopiedHeader(header, "extra-cross-bank-header"),
            new ByteRange(0x3FF80, 0x100), "ab-image");
        IcLayout changed = original with
        {
            Fields = original.Fields.Add(across),
            MetadataMembership = [.. original.Fields.Select(static field => field.Id)],
        };
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, changed);

        string[] differences = Measure(changed, expected, projection);

        Assert.Contains(IcMetadataProjector.Project(changed with { MetadataMembership = null }).Errors,
            static error => error.Code == IcFileErrorCode.RegionOutsideParent && error.Subject == "metadata.bank-range");
        Assert.Equal(
            IcMetadataComparisonInventory.Expected(16).Order(StringComparer.Ordinal),
            differences.Order(StringComparer.Ordinal));
    }

    private static IcLocatedField MovedHeader(IcLocatedField header, ByteRange range, string within)
    {
        IcLocator.Range locator = Assert.IsType<IcLocator.Range>(header.Resolved.At);
        IcEndpoint.Absolute endpoint = Assert.IsType<IcEndpoint.Absolute>(locator.Endpoint);
        YamlMapping at = IcDocument.Map(IcDocument.Required(header.Resolved.Declaration, "at"));
        Dictionary<string, string> changes = new(StringComparer.Ordinal)
        {
            ["start"] = $"0x{range.Start:X}",
            ["end"] = $"0x{range.EndExclusive:X}",
            ["within"] = within,
        };
        YamlMapping movedAt = at with
        {
            Entries = [.. at.Entries.Select(entry => changes.TryGetValue(entry.Key.Text, out string? text)
                ? entry with { Value = new YamlScalar(YamlScalarKind.String, text, entry.Value.Mark) }
                : entry)],
        };
        return header with
        {
            Resolved = header.Resolved with
            {
                At = locator with { Endpoint = endpoint with { Range = range }, Within = within },
                Declaration = header.Resolved.Declaration with
                {
                    Entries = [.. header.Resolved.Declaration.Entries.Select(entry =>
                        entry.Key.Text == "at" ? entry with { Value = movedAt } : entry)],
                },
            },
        };
    }

    // The structure id also names the local address space of every span.
    private static IcLocatedField CopiedHeader(IcLocatedField header, string id)
    {
        return header with
        {
            Id = id,
            Resolved = header.Resolved with
            {
                Id = id,
                Declaration = IcDocument.Map(Renamed(header.Resolved.Declaration, header.Id, id)),
            },
        };
    }

    private static YamlNode Renamed(YamlNode node, string from, string to)
    {
        return node switch
        {
            YamlScalar scalar when scalar.Text == from => scalar with { Text = to },
            YamlMapping mapping => mapping with
            {
                Entries = [.. mapping.Entries.Select(entry => entry with { Value = Renamed(entry.Value, from, to) })],
            },
            YamlSequence sequence => sequence with { Items = [.. sequence.Items.Select(item => Renamed(item, from, to))] },
            _ => node,
        };
    }

    private static (FirmwareMetadataStructure A, FirmwareMetadataStructure B) DerivedReferenceBaseHeaders(
        BankReplaceRouteBinding binding, FirmwareMetadataStructure aHeader)
    {
        CapabilityRouteIdentity identity = new(binding.Layout.IcId, ExperienceIds.AbMerge,
            "selector-free", binding.Definition.Layout.MapId);
        CompiledComposition compiled = CanonicalCompiledRouteInventory.Resolve(identity).Composition;
        FirmwareImageMap map = compiled.V2Details.Provenance.ResolvedMap.ImageMap;
        // Lowering owns the region-instance delta. Read its typed result instead
        // of recomputing the distance between A and B in this comparison.
        ScalarTransform transform = Assert.IsType<ScalarTransform>(Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.OperationId == "relocate-tpb-diff").ScalarTransform);
        Assert.Equal(ScalarTransformAddendSourceKind.RegionInstanceDelta, transform.AddendSource.Kind);
        FirmwareRegionInstance[] instances = [.. map.RegionSets.SelectMany(static set => set.RegionInstances)];
        FirmwareRegionInstance a = Assert.Single(instances, instance => instance.InstanceId == transform.AddendSource.SourceRegionInstanceId);
        FirmwareRegionInstance b = Assert.Single(instances, instance => instance.InstanceId == transform.AddendSource.TargetRegionInstanceId);
        FirmwareAbsoluteRangeLocator aLocator = Assert.IsType<FirmwareAbsoluteRangeLocator>(aHeader.Locator);
        string templateRegion = Assert.Single(a.ResolvedRegionIds, pair => pair.Value == aLocator.AllowedResultRegionId).Key;
        ByteRange range = new(checked(aLocator.Range.Range.Start + (long)transform.Addend), aHeader.LengthBytes);
        FirmwareMetadataStructure effectiveA = new(aHeader.StructureId, CompositionAddressSpaceIds.ReferenceBase,
            aHeader.Definition, aLocator);
        FirmwareMetadataStructure effectiveB = new("type-ab-tpb-tp-flash-header", CompositionAddressSpaceIds.ReferenceBase,
            aHeader.Definition, new FirmwareAbsoluteRangeLocator(
                new FirmwareAddressedRange(aLocator.Range.AddressSpaceId, range), b.ResolvedRegionIds[templateRegion]));
        return (effectiveA, effectiveB);
    }
}
