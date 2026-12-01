// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires exact geometry-only view ownership without broadening metadata inspection admission.</summary>
public sealed partial class IcMetadataOwnerFactTests
{
    /// <summary>Both V2 version discriminator maps coexist with all complete inspection envelopes.</summary>
    [Fact]
    public void GeometryDiscriminatorsDoNotBecomeMetadataInspectionViews()
    {
        _ = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Success>(
            IcMetadataEnvelopeProjector.Project(fixture.Catalog, new string('a', 64)));
    }

    /// <summary>Each identity, geometry, metadata, access and evidence component is independently required.</summary>
    [Theory]
    [InlineData("id", "DanglingReference", "metadata-views.canonical-view")]
    [InlineData("map", "DanglingReference", "metadata-views.canonical-view")]
    [InlineData("members", "DanglingReference", "metadata-views.canonical-view")]
    [InlineData("metadata", "DanglingReference", "metadata-views.canonical-view")]
    [InlineData("access", "DanglingReference", "metadata-views.canonical-view")]
    [InlineData("evidence", "DanglingReference", "metadata-views.canonical-view")]
    [InlineData("family", "MissingFact", "metadata-views.provider-ownership")]
    [InlineData("version", "MissingFact", "metadata-views.provider-ownership")]
    [InlineData("source-hash", "MissingFact", "metadata-views.provider-ownership")]
    [InlineData("capacity", "DanglingReference", "metadata-views.canonical-view")]
    public void ChangedGeometryDiscriminatorFactIsRefused(string changedFact, string code, string subject)
    {
        IcFacts ic = fixture.Catalog.Ics["ic/nt51925.yaml"];
        IcReadView original = ic.ReadViews["nt51925-standard-merge-256k"];
        IcMetadataViewSource source = Assert.IsType<IcMetadataViewSource>(original.Source);
        IcReadView changed = changedFact switch
        {
            "id" => original with { Id = "undeclared-view" },
            "map" => original with { MapId = "undeclared-map" },
            "members" => original with { Members = ["NT51926"] },
            "metadata" => original with
            {
                MetadataBindings = fixture.Catalog.Ics["ic/nt51929.yaml"].ReadViews.Values
                .First(static view => !view.MetadataBindings.IsEmpty).MetadataBindings
            },
            "access" => original with { Access = RegionAccessKind.Whole },
            "evidence" => original with { EvidenceRefs = original.EvidenceRefs.SetItem(0, "undeclared-evidence") },
            "family" => original with { Source = source with { FamilyId = "undeclared-family" } },
            "version" => original with { Source = source with { FamilyVersion = "undeclared-version" } },
            "source-hash" => original with { Source = source with { ContentHash = new string('0', 64) } },
            "capacity" => original with { CapacityBytes = original.CapacityBytes + 1 },
            _ => throw new ArgumentOutOfRangeException(nameof(changedFact)),
        };
        IcRuleCatalog catalog = WithDiscriminatorIc(ic with { ReadViews = ic.ReadViews.SetItem(original.Id, changed) });

        IcFileError error = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure>(
            IcMetadataEnvelopeProjector.Project(catalog, new string('a', 64))).Error;

        Assert.Equal(Enum.Parse<IcFileErrorCode>(code), error.Code);
        Assert.Equal(subject, error.Subject);
    }

    /// <summary>A geometry discriminator cannot survive removal of its explicit version-slot authority.</summary>
    [Fact]
    public void GeometryDiscriminatorRequiresTheExplicitCommonFirmwareVersionSlot()
    {
        IcFacts ic = fixture.Catalog.Ics["ic/nt51925.yaml"];
        IcReadView view = ic.ReadViews["nt51925-standard-merge-256k"];
        IcMetadataFamilyEnvelope envelope = Assert.Single(ic.MetadataFamilies,
            owner => owner.SourceContentHash == Assert.IsType<IcMetadataViewSource>(view.Source).ContentHash);
        JsonObject document = Assert.IsType<JsonObject>(JsonNode.Parse(envelope.DocumentJson));
        JsonArray maps = Assert.IsType<JsonArray>(document["imageMaps"]);
        JsonObject map = Assert.IsType<JsonObject>(Assert.Single(maps,
            candidate => candidate?["mapId"]?.GetValue<string>() == view.MapId));
        Assert.True(Assert.IsType<JsonObject>(map["applicability"]).Remove("commonFirmwareVersionFrom"));
        IcRuleCatalog catalog = WithDiscriminatorIc(ic with
        {
            MetadataFamilies = [.. ic.MetadataFamilies.Select(owner => owner == envelope
                ? owner with { DocumentJson = document.ToJsonString() } : owner)],
        });

        IcFileError error = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure>(
            IcMetadataEnvelopeProjector.Project(catalog, new string('a', 64))).Error;

        Assert.Equal(IcFileErrorCode.DanglingReference, error.Code);
        Assert.Equal("metadata-views.canonical-view", error.Subject);
    }

    /// <summary>A family without the provider role cannot own a discriminator view.</summary>
    [Fact]
    public void GeometryDiscriminatorRequiresTheMetadataProviderRole()
    {
        IcFacts ic = fixture.Catalog.Ics["ic/nt51925.yaml"];
        IcRuleCatalog catalog = WithDiscriminatorIc(ic with
        {
            MetadataFamilies = [.. ic.MetadataFamilies.Select(static owner => owner with { MetadataProvider = false })],
        });

        IcFileError error = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure>(
            IcMetadataEnvelopeProjector.Project(catalog, new string('a', 64))).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("metadata-views.provider-ownership", error.Subject);
    }

    /// <summary>A full-image inspection owner cannot acquire an additional geometry-only role.</summary>
    [Fact]
    public void GeometryDiscriminatorCannotExtendAFullImageInspectionOwner()
    {
        IcFacts ic = fixture.Catalog.Ics["ic/nt51925.yaml"];
        IcReadView view = ic.ReadViews["nt51925-standard-merge-256k"];
        IcMetadataFamilyEnvelope envelope = Assert.Single(ic.MetadataFamilies,
            owner => owner.SourceContentHash == Assert.IsType<IcMetadataViewSource>(view.Source).ContentHash);
        JsonObject document = Assert.IsType<JsonObject>(JsonNode.Parse(envelope.DocumentJson));
        JsonArray maps = Assert.IsType<JsonArray>(document["imageMaps"]);
        JsonObject map = Assert.IsType<JsonObject>(Assert.Single(maps,
            candidate => candidate?["mapId"]?.GetValue<string>() == view.MapId));
        JsonArray emptyMetadata = [];
        JsonObject inspection = new()
        {
            ["viewId"] = "synthetic-inspection",
            ["mapId"] = view.MapId,
            ["memberIds"] = Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(map["applicability"])["memberIds"]).DeepClone(),
            ["metadataBindings"] = emptyMetadata,
            ["evidenceRefs"] = Assert.IsType<JsonArray>(map["evidenceRefs"]).DeepClone(),
        };
        JsonArray inspectionViews = [inspection];
        document["fullImageMetadataViews"] = inspectionViews;
        IcReadView inspectionView = view with { Id = "synthetic-inspection" };
        IcFacts changed = ic with
        {
            MetadataFamilies = [.. ic.MetadataFamilies.Select(owner => owner == envelope
                ? owner with { DocumentJson = document.ToJsonString() } : owner)],
            ReadViews = ImmutableDictionary<string, IcReadView>.Empty.Add(inspectionView.Id, inspectionView),
        };
        _ = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Success>(
            IcMetadataEnvelopeProjector.Project(WithDiscriminatorIc(changed), new string('a', 64)));

        IcFileError error = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure>(
            IcMetadataEnvelopeProjector.Project(WithDiscriminatorIc(changed with
            {
                ReadViews = changed.ReadViews.AddRange(ic.ReadViews),
            }), new string('a', 64))).Error;

        Assert.Equal(IcFileErrorCode.DanglingReference, error.Code);
        Assert.Equal("metadata-views.canonical-view", error.Subject);
    }

    private IcRuleCatalog WithDiscriminatorIc(IcFacts ic)
    {
        return fixture.Catalog with { Ics = fixture.Catalog.Ics.SetItem(ic.SourcePath, ic) };
    }
}
