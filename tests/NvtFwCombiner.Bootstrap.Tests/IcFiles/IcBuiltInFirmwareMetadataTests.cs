// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares admitted embedded sources and the independently loaded V2 expected products.</summary>
public sealed class IcBuiltInFirmwareMetadataFixture
{
    internal IcBuiltInFirmwareSource Ic { get; } = new(BuiltInIcTreeSource.Instance);

    internal IcRuleCatalog Catalog { get; } = LoadCatalog();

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
public sealed partial class IcBuiltInFirmwareMetadataTests(IcBuiltInFirmwareMetadataFixture fixture)
    : IClassFixture<IcBuiltInFirmwareMetadataFixture>
{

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

    /// <summary>A loose AB component group only validates positions, so it yields no single definition.</summary>
    [Fact]
    public void LooseAbGroupDoesNotInventSingleDefinition()
    {
        BuiltInIcMetadataFieldRequest request = new("ic/nt51950.yaml", "nt51950-ab-merge-1024k-ab-merge-banks", "version-info");
        IcLayout layout = fixture.Catalog.Ics[request.SourcePath].Layouts[request.LayoutId];
        IcLocatedField field = layout.Fields.First(field => field.Id == request.FieldId);
        IcMetadataProjection projection = Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(
            IcMetadataProjector.ProjectField(layout, field)).Value;

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            fixture.Ic.ReadMetadataDefinition(request)).Refusal;

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
        Assert.Empty(projection.Bindings);
        Assert.Empty(projection.Selections);
        Assert.Empty(projection.Errors);
        Assert.Empty(projection.RequiredStructureIds);
        Assert.Empty(projection.FormattedProjections);
        Assert.Empty(projection.FormatPolicies);
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            "Metadata.Field[version-info].SingleDefinition"), refusal);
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

}
