// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares admitted embedded sources and the independently loaded V2 expected products.</summary>
public sealed class IcBuiltInFirmwareMetadataFixture
{
    internal IcBuiltInFirmwareSource Ic { get; } = new(BuiltInIcTreeSource.Instance);

    internal IBuiltInFirmwareSource V2 { get; } = new V2BuiltInFirmwareSource();

    internal IcRuleCatalog Catalog { get; } = LoadCatalog();

    internal static (FirmwareMetadataStructureDefinitionReferenceDocument Reference,
        FirmwareMetadataStructureDefinition Definition)[] ProviderDefinitions()
    {
        return [.. BuiltInV2BundleRegistry.TrustIndex.Bundles.SelectMany(bundle =>
            bundle.MetadataProviderFamilies.SelectMany(identity =>
            {
                FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[bundle.BundleDirectory]
                    .GetDisclosureFamily(identity);
                return family.MetadataSets.SelectMany(static set => set.Structures)
                    .Select(static structure => structure.Definition).DistinctBy(static definition => definition.DefinitionId)
                    .Select(definition => (new FirmwareMetadataStructureDefinitionReferenceDocument(
                        family.FamilyId, family.FamilyVersion, family.FamilyContentHash, definition.DefinitionId), definition));
            }))];
    }

    internal BuiltInIcMetadataFieldRequest[] Candidates(string definitionId)
    {
        return [.. Catalog.Ics.SelectMany(pair => pair.Value.Layouts.Values.SelectMany(layout =>
            layout.Fields.Where(field => field.DefinitionId == definitionId &&
                (layout.MetadataMembership is not { } membership || membership.Contains(field.Id, StringComparer.Ordinal)))
                .Select(field => new BuiltInIcMetadataFieldRequest(pair.Key, layout.Id, field.Id))))];
    }

    private static IcRuleCatalog LoadCatalog()
    {
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);
        return Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(IcFileTreeLoader.Load(capture.Sources)).Value;
    }
}

/// <summary>Compares complete values and exact refusal inventories without switching the production source.</summary>
public sealed class IcBuiltInFirmwareMetadataTests(IcBuiltInFirmwareMetadataFixture fixture)
    : IClassFixture<IcBuiltInFirmwareMetadataFixture>
{
    /// <summary>All thirty provider definition shapes have an independent complete IC field projection.</summary>
    [Fact]
    public void EveryProviderDefinitionShapeMatchesAllAvailableIcDeclarations()
    {
        (FirmwareMetadataStructureDefinitionReferenceDocument Reference,
            FirmwareMetadataStructureDefinition Definition)[] expected = IcBuiltInFirmwareMetadataFixture.ProviderDefinitions();

        Assert.Equal(30, expected.Length);
        Assert.All(expected, CompareDefinitionShape);
    }

    /// <summary>All thirty exact provider requests remain refused despite equal local shapes.</summary>
    [Fact]
    public void ExactProviderOwnershipIsNeverInferredFromAnEqualDefinitionId()
    {
        (FirmwareMetadataStructureDefinitionReferenceDocument Reference,
            FirmwareMetadataStructureDefinition Definition)[] expected = IcBuiltInFirmwareMetadataFixture.ProviderDefinitions();

        Assert.Equal(30, expected.Length);
        Assert.All(expected, CompareExactProviderRefusal);
    }

    /// <summary>All fifteen view/member products retain individual missing facts, including both empty views.</summary>
    [Fact]
    public void EveryFullImagePlanNamesItsMissingEnvelopeAndSourceIdentity()
    {
        IReadOnlyList<MetadataPlanDefinition> expected = fixture.V2.CreateFullImageMetadataPlans().Require();

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Refused>(fixture.Ic.CreateFullImageMetadataPlans()).Refusal;

        Assert.Equal(15, expected.Count);
        Assert.Equal(2, expected.Count(static plan => plan.Entries.Count == 0));
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("FullImageMetadata.CompletePlans", refusal.Fact);
        Assert.Equal(expected.Select(FullImageItem), refusal.MetadataItems.Select(static item => item.Item));
        Assert.All(refusal.MetadataItems, static item => Assert.Equal(
            ["FullImageMetadata.CanonicalFamilyMapAndMetadataSetBindings", "FullImageMetadata.TrustedSourceIdentity"], item.MissingFacts));
    }

    /// <summary>All eleven published ICs have explicit disclosure refusals instead of invented standalone facts.</summary>
    [Fact]
    public void EveryDisclosureIcNamesItsMissingProductFacts()
    {
        CanonicalCapabilityDisclosure expected = fixture.V2.CreateCapabilityDisclosure([], []).Require();
        string[] icIds = [.. expected.GetProfileSummaries("standard-merge").Select(static profile => profile.IcId)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            fixture.Ic.CreateCapabilityDisclosure([], [])).Refusal;

        Assert.Equal(11, icIds.Length);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.CompleteInventory", refusal.Fact);
        Assert.Equal(icIds, refusal.MetadataItems.Select(static item => item.Item));
        Assert.All(refusal.MetadataItems, static item => Assert.Equal(
            ["Disclosure.ProfileSummaryIdentityAndAdmission", "Disclosure.FamilyRelationshipsAndEvidence",
                "Disclosure.NumberChoicesAndDpPerspective"], item.MissingFacts));
    }

    /// <summary>Complete policy equality cannot supply the missing configuration family.</summary>
    [Fact]
    public void ConfigurationPolicyEqualityDoesNotSupplyTheFamilyEnvelope()
    {
        FirmwareFamilyResolutionDefinition expected = fixture.V2.LoadConfigurationFamily().Require();
        BuiltInIcMetadataFieldRequest[] requests = [.. fixture.Catalog.Ics.SelectMany(pair => pair.Value.Layouts.Values
            .SelectMany(layout => layout.Fields.Where(static field => field.Id == "nt51950-partial-family-ab-event-buffer")
                .Select(field => new BuiltInIcMetadataFieldRequest(pair.Key, layout.Id, field.Id))))];

        Assert.NotEmpty(requests);
        Assert.All(requests, request => Assert.Null(IcContractStructuralComparer.FirstDifference(
            expected.AbFormatPolicy, fixture.Ic.ReadFormatPolicy(request).Require(), "FormatPolicy")));
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused>(
            fixture.Ic.LoadConfigurationFamily()).Refusal;
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            "Configuration.FamilyIdentityAndMetadataEnvelope"), refusal);
    }

    /// <summary>Unknown source, layout and membership fail with the exact requested fact.</summary>
    [Theory]
    [InlineData("missing", "missing", "missing", "Metadata.Source[missing]")]
    [InlineData("ic/nt51950.yaml", "missing", "missing", "Metadata.Layout[missing]")]
    [InlineData("ic/nt51950.yaml", "logical-output", "missing", "Metadata.Field[missing].Membership")]
    public void UnknownMetadataDeclarationFailsClosed(string source, string layout, string field, string fact)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            fixture.Ic.ReadMetadataDefinition(new(source, layout, field))).Refusal;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact, fact), refusal);
    }

    /// <summary>A real incomplete AB declaration retains the projector's complete located error.</summary>
    [Fact]
    public void IncompleteAbFieldPreservesTheWholeProjectionError()
    {
        BuiltInIcMetadataFieldRequest request = new("ic/nt51950.yaml", "nt51950-ab-merge-1024k-ab-merge-banks", "version-info");
        IcLayout layout = fixture.Catalog.Ics[request.SourcePath].Layouts[request.LayoutId];
        IcLocatedField field = layout.Fields.First(field => field.Id == request.FieldId);
        IcFileError expected = Assert.IsType<IcFileResult<IcMetadataProjection>.Failure>(
            IcMetadataProjector.ProjectField(layout, field)).Error;

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            fixture.Ic.ReadMetadataDefinition(request)).Refusal;

        Assert.Equal(IcFileErrorCode.MissingField, expected.Code);
        Assert.Equal("at.within", expected.Subject);
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
            "Metadata.Field[version-info].at.within", expected), refusal);
    }

    /// <summary>Fields explicitly excluded by metadata membership cannot be resurrected by direct requests.</summary>
    [Fact]
    public void EveryExcludedFieldRemainsRefused()
    {
        BuiltInIcMetadataFieldRequest[] excluded = [.. fixture.Catalog.Ics.SelectMany(pair => pair.Value.Layouts.Values
            .SelectMany(layout => layout.Fields.Where(field => layout.MetadataMembership is { } membership &&
                !membership.Contains(field.Id, StringComparer.Ordinal))
                .Select(field => new BuiltInIcMetadataFieldRequest(pair.Key, layout.Id, field.Id))))];

        Assert.NotEmpty(excluded);
        Assert.All(excluded, request => Assert.Equal(
            new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact, $"Metadata.Field[{request.FieldId}].Membership"),
            Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
                fixture.Ic.ReadMetadataDefinition(request)).Refusal));
    }

    /// <summary>An isolated definition does not erase unknown integrity from the containing layout.</summary>
    [Fact]
    public void IndependentDefinitionProjectionDoesNotAdmitUnknownLayoutIntegrity()
    {
        BuiltInIcMetadataFieldRequest request = fixture.Candidates("dpcmi").OrderBy(static candidate => candidate.SourcePath,
            StringComparer.Ordinal).ThenBy(static candidate => candidate.LayoutId, StringComparer.Ordinal).First();
        IcLayout layout = fixture.Catalog.Ics[request.SourcePath].Layouts[request.LayoutId];

        _ = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available>(
            fixture.Ic.ReadMetadataDefinition(request));
        IcMetadataProjection completeLayout = IcMetadataProjector.Project(layout);

        Assert.False(completeLayout.IsComplete);
        Assert.Contains(completeLayout.Errors, static error => error.Subject == "integrity.header-crc");
    }

    /// <summary>Wrong family, version, source hash or definition identity never resolves by a matching shape.</summary>
    [Theory]
    [InlineData("missing", "1.4.1", "dpcmi")]
    [InlineData("nt51917-nt51927-nt51928-canonical-container", "missing", "dpcmi")]
    [InlineData("nt51917-nt51927-nt51928-canonical-container", "1.4.1", "missing")]
    public void UnownedExactReferenceNeverResolves(string family, string version, string definition)
    {
        FirmwareMetadataStructureDefinitionReferenceDocument reference = new(family, version, new string('0', 64), definition);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            fixture.Ic.ResolveMetadataDefinition(reference)).Refusal;

        Assert.Equal("Metadata.ExactProviderDefinition", refusal.Fact);
        Assert.Equal(["Metadata.ProviderDefinitionOwnership"], Assert.Single(refusal.MetadataItems).MissingFacts);
    }

    /// <summary>A changed shape fails the same complete typed comparison used by the positive inventory.</summary>
    [Fact]
    public void DefinitionComparisonDetectsChangedIdentity()
    {
        FirmwareMetadataStructureDefinition original = IcBuiltInFirmwareMetadataFixture.ProviderDefinitions()[0].Definition;
        FirmwareMetadataStructureDefinition changed = new("changed", original.LengthBytes, original.Fields,
            original.Assertions, original.Relations, original.TypedDefinition);

        Assert.NotNull(IcMetadataStructuralComparer.FirstDifference(ComparisonStructure(original), ComparisonStructure(changed)));
    }

    private void CompareDefinitionShape((FirmwareMetadataStructureDefinitionReferenceDocument Reference,
        FirmwareMetadataStructureDefinition Definition) item)
    {
        BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>[] projected =
            [.. fixture.Candidates(item.Definition.DefinitionId).Select(fixture.Ic.ReadMetadataDefinition)];
        BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available[] available =
            [.. projected.OfType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available>()];
        Assert.NotEmpty(available);
        Assert.All(available, actual => Assert.Null(IcMetadataStructuralComparer.FirstDifference(
            ComparisonStructure(item.Definition), ComparisonStructure(actual.Value))));
    }

    private void CompareExactProviderRefusal((FirmwareMetadataStructureDefinitionReferenceDocument Reference,
        FirmwareMetadataStructureDefinition Definition) item)
    {
        FirmwareMetadataStructureDefinition expected = fixture.V2.ResolveMetadataDefinition(item.Reference).Require();
        Assert.Null(IcMetadataStructuralComparer.FirstDifference(ComparisonStructure(item.Definition), ComparisonStructure(expected)));
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            fixture.Ic.ResolveMetadataDefinition(item.Reference)).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Metadata.ExactProviderDefinition", refusal.Fact);
        Assert.Equal($"{item.Reference.FamilyId}@{item.Reference.FamilyVersion}/{item.Reference.FamilyContentHash}/{item.Reference.StructureId}",
            Assert.Single(refusal.MetadataItems).Item);
    }

    private static FirmwareMetadataStructure ComparisonStructure(FirmwareMetadataStructureDefinition definition)
    {
        return new FirmwareMetadataStructure("comparison", "comparison", definition,
            new FirmwareRegionRelativeLocator("comparison", 0, "comparison"));
    }

    private static string FullImageItem(MetadataPlanDefinition plan)
    {
        CanonicalFullImageMetadataContext context = plan.FullImageContext ?? throw new InvalidDataException("Missing full-image context.");
        return $"{context.Family.FamilyId}/{context.View.ViewId}/{context.MemberId}";
    }
}
