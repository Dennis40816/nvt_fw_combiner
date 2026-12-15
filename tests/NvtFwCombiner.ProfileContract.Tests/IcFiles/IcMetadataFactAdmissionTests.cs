// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks explicit metadata facts and fail-closed projection contracts.</summary>
public sealed class IcMetadataFactAdmissionTests
{
    /// <summary>A missing hex digit in a marker is located at its byte declaration.</summary>
    [Fact]
    public void IncompleteBackupMarkerIdentifiesTheBytesField()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51917.facts.yaml",
            "bytes: \"004e5654\"", "bytes: \"004e565\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("bytes", error.Subject);
    }

    /// <summary>An optional source name survives the source model and Domain field.</summary>
    [Fact]
    public void SourceNameSurvivesAsAnExplicitFieldFact()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcLocatedField field = catalog.Ics["ic/nt51923.yaml"].Layouts["nt51923-standard-merge-256k"].Fields
            .First(static field => field.Id == "firmware-config-general-parameters");
        IcMetadataProjection projection = IcFileAssertions.Success(IcMetadataProjector.ProjectField(
            catalog.Ics["ic/nt51923.yaml"].Layouts["nt51923-standard-merge-256k"], field));

        Assert.Equal("u8FWVersion", field.Resolved.Fields.First(static field => field.Id == "tp-firmware-version").SourceName);
        Assert.Equal("u8FWVersion", Assert.Single(projection.Structures).Fields
            .First(static field => field.FieldId == "tp-firmware-version").SourceName);
    }

    /// <summary>A shared byte shape retains its explicit per-IC logical definition identity.</summary>
    [Fact]
    public void LocatedEnvelopeKeepsItsProductDefinitionIdentity()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcLayout layout = catalog.Ics["ic/nt51923.yaml"].Layouts.Values.First(static layout => layout.Id.Contains("tp-work", StringComparison.Ordinal));
        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.Equal("nt51923-fwconfig-backup-envelope", projection.Structures
            .First(static structure => structure.StructureId == "nt51923-fwconfig-backup-envelope").Definition.DefinitionId);
    }

    /// <summary>A definition identity on a formatted group is an unused declaration and is refused.</summary>
    [Fact]
    public void DefinitionIdentityOnAGroupFailsClosed()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51926.facts.yaml",
            "definition: \"field-version-info-empty\"", "definition: \"field-version-info-empty\"\n        definition-id: \"unused\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("definition-id", error.Subject);
    }

    /// <summary>An absolute locator names the allowed physical region independently of artifact space.</summary>
    [Fact]
    public void AbsoluteLocatorKeepsDeclaredAllowedRegion()
    {
        IcLocatedField field = AbsoluteField("image");

        IcMetadataProjection projection = IcFileAssertions.Success(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field));

        FirmwareAbsoluteRangeLocator locator = Assert.IsType<FirmwareAbsoluteRangeLocator>(Assert.Single(projection.Structures).Locator);
        Assert.Equal("image", locator.AllowedResultRegionId);
        Assert.Equal("flash", locator.Range.AddressSpaceId);
        Assert.Equal("input", Assert.Single(projection.Structures).ArtifactBindingId);
    }

    /// <summary>The loader retains the allowed region in its typed placement model.</summary>
    [Fact]
    public void AbsolutePlacementModelKeepsItsAllowedRegionFact()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcLayout layout = catalog.Ics["ic/nt51929.yaml"].Layouts["nt51929-ab-merge-512k-ab-merge-ic-count1"];
        IcLocatedField header = layout.Fields.First(static field => field.Id == "type-ab-tpa-tp-flash-header");

        IcLocator.Range locator = Assert.IsType<IcLocator.Range>(header.Resolved.At);

        Assert.Equal("tpa-code", locator.Within);
    }

    /// <summary>An absolute locator cannot name an absent allowed region.</summary>
    [Fact]
    public void MissingAbsoluteAllowedRegionFailsClosed()
    {
        IcLocatedField field = AbsoluteField("missing");

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.DanglingReference);

        Assert.Equal("missing", error.Subject);
    }

    /// <summary>A non-series header field retains its declared logical index.</summary>
    [Fact]
    public void NonSeriesLogicalIndexIsPreserved()
    {
        IcLocatedField field = IndexedField(2);

        IcMetadataProjection projection = IcFileAssertions.Success(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field));

        FirmwareTpFlashHeaderDefinition header = Assert.IsType<FirmwareTpFlashHeaderDefinition>(Assert.Single(projection.Structures).Definition.TypedDefinition);
        Assert.Equal(2, Assert.Single(header.FieldSemantics).LogicalIndex);
    }

    /// <summary>Domain invariants reject a negative logical index.</summary>
    [Fact]
    public void NegativeLogicalIndexFailsClosed()
    {
        IcLocatedField field = IndexedField(-1);

        _ = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.InvalidField);
    }

    /// <summary>A deliberately empty map membership does not retain unrelated metadata fields.</summary>
    [Fact]
    public void EmptyMetadataMembershipIsAnExplicitEmptySelection()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcLayout layout = catalog.Ics["ic/nt51926.yaml"].Layouts["nt51926-standard-merge-256k"] with { MetadataMembership = [] };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.True(layout.MetadataMembership.HasValue);
        Assert.Empty(layout.MetadataMembership.GetValueOrDefault());
        Assert.Empty(projection.Structures);
        Assert.False(projection.IsComplete);
        Assert.Equal("integrity.header-crc", Assert.Single(projection.Errors).Subject);
    }

    /// <summary>A selected metadata member must exist in that exact layout.</summary>
    [Fact]
    public void DanglingMetadataMembershipFailsLoading()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51926.yaml",
            "metadata-membership: [\"nt51926-normal-tp-flash-header\", \"firmware-config-general-parameters\", \"dpcmi\", \"tp-svn\"]",
            "metadata-membership: [\"missing\"]");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DanglingReference);

        Assert.Equal("metadata-membership", error.Subject);
    }

    /// <summary>A logical identity cannot hide a different source definition of the same length.</summary>
    [Fact]
    public void SharedLogicalIdentityRejectsDifferentSourceDefinitions()
    {
        IcLocatedField first = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration) with { SourceDefinitionId = "first-source" };
        IcLocatedField second = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace("meta", "other", StringComparison.Ordinal)) with
        {
            DefinitionId = "meta",
            SourceDefinitionId = "second-source",
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(first, second));

        Assert.Equal("definition.source", Assert.Single(projection.Errors).Subject);
        Assert.False(projection.IsComplete);
    }

    /// <summary>A known formatter target is still refused on a structure that cannot consume it.</summary>
    [Fact]
    public void UnusedFormatterTargetFailsSchemaAdmission()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("definitions/firmware-config-general-parameters.yaml",
            "kind: \"structure\"", "kind: \"structure\"\ntarget: \"common-firmware-version\"");

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);
    }

    /// <summary>An owner-declared result region cannot admit bytes outside its half-open range.</summary>
    [Fact]
    public void AbsoluteLocatorOutsideAllowedRegionFailsClosed()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace(
            "region: \"image\"\n  offset: \"0x0\"\n  length: \"0x10\"",
            "start: \"0x100\"\n  end: \"0x110\"\n  within: \"image\"", StringComparison.Ordinal));

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("at.within", error.Subject);
    }

    private static IcLocatedField AbsoluteField(string region)
    {
        string declaration = IcMetadataTestFactory.Declaration.Replace(
            "region: \"image\"\n  offset: \"0x0\"\n  length: \"0x10\"",
            $"start: \"0x0\"\n  end: \"0x10\"\n  within: \"{region}\"", StringComparison.Ordinal);
        return IcMetadataTestFactory.Field(declaration);
    }

    private static IcLocatedField IndexedField(int index)
    {
        return IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace("subject: \"header\"",
            FormattableString.Invariant($"subject: \"header\"\n    logical-index: {index}"), StringComparison.Ordinal));
    }
}
