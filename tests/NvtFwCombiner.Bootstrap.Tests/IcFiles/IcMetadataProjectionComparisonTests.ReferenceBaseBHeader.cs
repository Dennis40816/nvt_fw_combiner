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
        YamlMapping at = IcDocument.Map(IcDocument.Required(header.Resolved.Declaration, "at"));
        YamlMapping movedAt = at with
        {
            Entries = [.. at.Entries.Select(static entry => entry.Key.Text switch
            {
                "start" => entry with { Value = new YamlScalar(YamlScalarKind.String, "0x47104", entry.Value.Mark) },
                "end" => entry with { Value = new YamlScalar(YamlScalarKind.String, "0x47204", entry.Value.Mark) },
                _ => entry,
            })],
        };
        IcLocatedField moved = header with
        {
            Resolved = header.Resolved with
            {
                At = locator with { Endpoint = endpoint with { Range = movedRange } },
                Declaration = header.Resolved.Declaration with
                {
                    Entries = [.. header.Resolved.Declaration.Entries.Select(entry =>
                        entry.Key.Text == "at" ? entry with { Value = movedAt } : entry)],
                },
            },
        };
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

    /// <summary>Another candidate for the IC bank header selector cannot hide behind the two known ids.</summary>
    [Fact]
    public void ReferenceBaseComparisonDetectsAnExtraHeaderCandidate()
    {
        const string file = "ic/nt51929.yaml";
        const string layoutId = "nt51929-ab-merge-512k-ab-replace-ic-count2";
        const string extraId = "extra-b-header";
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLocatedField header = Assert.Single(original.Fields, static field => field.Id == "type-ab-tpb-tp-flash-header");
        IcLocatedField extra = header with
        {
            Id = extraId,
            Required = false,
            Resolved = header.Resolved with { Id = extraId, Required = false },
        };
        IcLayout changed = original with { Fields = original.Fields.Add(extra) };
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, changed);

        string[] differences = Measure(changed, expected, projection);

        string[] expectedDifferences =
        [
            .. IcMetadataComparisonInventory.Expected(16),
            $"Structures[{extraId}]: <absent> != <present>",
        ];
        Assert.Equal(expectedDifferences.Order(StringComparer.Ordinal), differences.Order(StringComparer.Ordinal));
    }

    private static FirmwareMetadataStructure DerivedReferenceBaseBHeader(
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
        return new FirmwareMetadataStructure("type-ab-tpb-tp-flash-header", CompositionAddressSpaceIds.ReferenceBase,
            aHeader.Definition, new FirmwareAbsoluteRangeLocator(
                new FirmwareAddressedRange(aLocator.Range.AddressSpaceId, range), b.ResolvedRegionIds[templateRegion]));
    }
}
