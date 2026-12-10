// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Projects the retained Standard templates without relaxing native metadata admission.</summary>
public sealed partial class IcMetadataEnvelopeGraphTests
{
    /// <summary>The two Standard templates and the AB-only companion retain their native metadata.</summary>
    [Fact]
    public void CapacityFreeStandardMetadataUsesOnlyRetainedTemplates()
    {
        ImmutableArray<IcProjectedMetadataFamily> projected = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Success>(
            IcMetadataEnvelopeProjector.Project(fixture.Catalog, new string('a', 64))).Value;
        FirmwareFamilyResolutionDefinition family = Assert.Single(projected, static item =>
            item.Family.FamilyId == "nt51950-nt51951-dp-perspective").Family;

        Assert.Equal(["nt51950-standard-merge-256k", "nt51950-standard-merge-512k", "nt51951-standard-merge-512k"],
            family.ImageMaps.Select(static map => map.MapId).Order(StringComparer.Ordinal));
        Assert.Equal(["nt51950-standard-merge-256k-full-image-metadata", "nt51950-standard-merge-512k-full-image-metadata", "nt51951-standard-merge-512k-full-image-metadata"],
            family.FullImageMetadataViews!.Select(static view => view.ViewId).Order(StringComparer.Ordinal));
        FirmwareImageMap companion = Assert.Single(family.ImageMaps, static map => map.MapId == "nt51950-standard-merge-512k");
        Assert.Equal(0x80000L, companion.CapacityBytes);
        Assert.DoesNotContain(fixture.Catalog.PublishedRoutes, static route =>
            route.Publication.Axes.MapVariant == "nt51950-standard-merge-512k");
        Assert.DoesNotContain(CompositionHostServices.CreateBuiltInFirmwareSource().CreateFullImageMetadataPlans().Require(),
            static plan => plan.FullImageContext?.View.ImageMap.MapId == "nt51950-standard-merge-512k");
    }

    /// <summary>Removing a retained native view still fails the complete-envelope guard.</summary>
    [Theory]
    [InlineData("ic/nt51950.yaml", "nt51950-standard-merge-256k-full-image-metadata")]
    [InlineData("ic/nt51950.yaml", "nt51950-standard-merge-512k-full-image-metadata")]
    [InlineData("ic/nt51951.yaml", "nt51951-standard-merge-512k-full-image-metadata")]
    public void CapacityFreeStandardMetadataRejectsMissingRetainedView(string path, string view)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(view);
        IcFacts owner = fixture.Catalog.Ics[path];
        IcRuleCatalog changed = fixture.Catalog with
        {
            Ics = fixture.Catalog.Ics.SetItem(path, owner with { ReadViews = owner.ReadViews.Remove(view) }),
        };

        IcFileError error = ProjectFailure(changed);

        Assert.Equal("metadata-views.complete-envelope", error.Subject);
        Assert.Equal(view, error.RelatedSubject);
    }
}
