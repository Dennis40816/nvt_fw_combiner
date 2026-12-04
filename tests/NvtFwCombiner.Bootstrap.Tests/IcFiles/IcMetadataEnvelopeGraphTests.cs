// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Negative controls for metadata ownership and native-view consistency.</summary>
public sealed partial class IcMetadataEnvelopeGraphTests(IcBuiltInFirmwareMetadataFixture fixture)
    : IClassFixture<IcBuiltInFirmwareMetadataFixture>
{
    /// <summary>Equal family identities cannot silently choose one of two declarations.</summary>
    [Fact]
    public void DuplicateMetadataProviderIdentityIsRefused()
    {
        IcFacts owner = fixture.Catalog.Ics.Values.First(static ic => !ic.MetadataFamilies.IsEmpty);
        IcFacts changed = owner with { MetadataFamilies = [.. owner.MetadataFamilies, owner.MetadataFamilies[0]] };
        IcRuleCatalog catalog = fixture.Catalog with { Ics = fixture.Catalog.Ics.SetItem(owner.SourcePath, changed) };

        IcFileError error = ProjectFailure(catalog);

        Assert.Equal(IcFileErrorCode.DuplicateId, error.Code);
        Assert.Equal("metadata-families.identity", error.Subject);
    }

    /// <summary>A native read-view change cannot be ignored by a copied envelope.</summary>
    [Fact]
    public void ChangedNativeViewEvidenceIsRefused()
    {
        IcFacts owner = fixture.Catalog.Ics["ic/nt51929.yaml"];
        IcReadView view = owner.ReadViews["nt51919-nt51929-nt51932-perfect-map-256k-full-image-metadata"];
        IcReadView changedView = view with { EvidenceRefs = [.. view.EvidenceRefs, "changed-evidence"] };
        IcFacts changed = owner with { ReadViews = owner.ReadViews.SetItem(view.Id, changedView) };
        IcRuleCatalog catalog = fixture.Catalog with { Ics = fixture.Catalog.Ics.SetItem(owner.SourcePath, changed) };

        IcFileError error = ProjectFailure(catalog);

        Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
        Assert.Equal("metadata-views.complete-envelope", error.Subject);
    }

    private static IcFileError ProjectFailure(IcRuleCatalog catalog)
    {
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);
        return Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure>(
            IcMetadataEnvelopeProjector.Project(catalog, capture.Identity.TreeDigest)).Error;
    }
}
