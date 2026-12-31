// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>One declared metadata field of one layout.</summary>
internal sealed record MetadataField(string SourcePath, string LayoutId, string FieldId);

/// <summary>Shares admitted embedded sources and the independently loaded V2 expected products.</summary>
public sealed class IcBuiltInFirmwareMetadataFixture
{
    internal IcBuiltInFirmwareSource Ic { get; } = new(BuiltInIcTreeSource.Instance);

    internal IcRuleCatalog Catalog { get; } = LoadCatalog();

    internal MetadataField[] Candidates(string definitionId)
    {
        return [.. Catalog.Ics.SelectMany(pair => pair.Value.Layouts.Values.SelectMany(layout =>
            layout.Fields.Where(field => field.DefinitionId == definitionId &&
                (layout.MetadataMembership is not { } membership || membership.Contains(field.Id, StringComparer.Ordinal)))
                .Select(field => new MetadataField(pair.Key, layout.Id, field.Id))))];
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

    /// <summary>A loose AB component group only validates positions, so it yields no single definition.</summary>
    [Fact]
    public void LooseAbGroupDoesNotInventSingleDefinition()
    {
        MetadataField request = new("ic/nt51950.yaml", "nt51950-ab-merge-1024k-ab-merge-banks", "version-info");
        IcLayout layout = fixture.Catalog.Ics[request.SourcePath].Layouts[request.LayoutId];
        IcLocatedField field = layout.Fields.First(field => field.Id == request.FieldId);
        IcMetadataProjection projection = Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(
            IcMetadataProjector.ProjectField(layout, field)).Value;

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
        Assert.Empty(projection.Bindings);
        Assert.Empty(projection.Selections);
        Assert.Empty(projection.Errors);
        Assert.Empty(projection.RequiredStructureIds);
        Assert.Empty(projection.FormattedProjections);
        Assert.Empty(projection.FormatPolicies);
    }

    /// <summary>An isolated definition does not erase unknown integrity from the containing layout.</summary>
    [Fact]
    public void IndependentDefinitionProjectionDoesNotAdmitUnknownLayoutIntegrity()
    {
        MetadataField request = fixture.Candidates("dpcmi").OrderBy(static candidate => candidate.SourcePath,
            StringComparer.Ordinal).ThenBy(static candidate => candidate.LayoutId, StringComparer.Ordinal).First();
        IcLayout layout = fixture.Catalog.Ics[request.SourcePath].Layouts[request.LayoutId];

        IcMetadataProjection isolated = Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(
            IcMetadataProjector.ProjectField(layout, layout.Fields.First(field => field.Id == request.FieldId))).Value;
        _ = Assert.Single(isolated.Structures.Select(static structure => structure.Definition).Distinct());
        IcMetadataProjection completeLayout = IcMetadataProjector.Project(layout);

        Assert.False(completeLayout.IsComplete);
        Assert.Contains(completeLayout.Errors, static error => error.Subject == "integrity.header-crc");
    }

}
