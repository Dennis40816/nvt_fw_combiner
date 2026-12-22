// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Preserves the plan pin boundary for real map-bound adapter compilation.</summary>
public sealed partial class BuiltInIcTreeSourceTests
{
    /// <summary>A resealed resource with a wrong plan pin still fails at plan admission for longer DP captures.</summary>
    [Theory]
    [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps", "nt51950-ab-merge-512k", 0x80001)]
    [InlineData("NT51950", "2-plus-ic", "nt51950-ab-cascade-maps", "nt51950-ab-merge-1024k", 0x100001)]
    [InlineData("NT51951", "selector-free", "nt51951-ab-merge-1024k", "nt51951-ab-merge-1024k", 0x100001)]
    public void MapBoundAdapterRejectsWrongPlanPinForLongerSource(
        string ic, string count, string mapVariant, string templateMapId, int length)
    {
        IcTreeResourceFixture fixture = new();
        IcBuiltInFirmwareSource baseline = new(fixture.Source());
        CapabilityRouteIdentity identity = new(ic, ExperienceIds.AbMerge, count, mapVariant);
        IcPublishedRoute row = baseline.Catalog.Require().PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            baseline.Catalog.Require(), ic, declaration.BindingId, declaration.Facts)).Value;
        _ = Assert.IsType<IcSourceEnvelope>(selection.Layout.SourceEnvelope);
        FirmwareImageMap map = baseline.ReadMetadataFamilies().Require().SelectMany(static family => family.Family.ImageMaps)
            .First(candidate => candidate.MapId == templateMapId);
        TopologySelection? topology = HeadlessRouteSelection.CreateTopologySelection(map.Applicability.TopologyRequirement, map.MapId);
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(baseline.Capture);
        IcFileSource publication = capture.Sources.First(file => file.Path.StartsWith("catalog/", StringComparison.Ordinal) &&
            file.Text.Contains(identity.RouteId, StringComparison.Ordinal) &&
            file.Text.Contains(declaration.V2PlanFingerprint, StringComparison.Ordinal));
        fixture.ReplaceAndResealTree(publication.Path,
            publication.Text.Replace(declaration.V2PlanFingerprint, new string('0', 64), StringComparison.Ordinal));
        IcBuiltInFirmwareSource source = new(fixture.Source());
        ICanonicalDynamicCompilationAdapter compiler = source.CreateDynamicCompiler().Require();
        FirmwareArtifactPayload[] artifacts = [new FirmwareArtifactPayload("dp-ab-input", new byte[length])];
        string[] slots = [.. selection.Plan.UsesInputs.Where(selection.Facts.ContainsKey)];

        compiler.Compile(identity, length, artifacts, slots, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadata, out IReadOnlyList<CompositionIssue> issues, topology);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            new IcBuiltInFirmwareRouteCompilation(source).CompileMapBoundPublication(identity, length, artifacts,
                slots, null, topology)).Refusal;

        Assert.Null(composition);
        Assert.Null(metadata);
        Assert.Equal(CapabilityCatalogIssueCodes.RouteUnavailable, Assert.Single(issues).Code);
        Assert.Equal("Dynamic.CanonicalPlanBinding", refusal.Fact);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
            Assert.IsType<IcPublishedPlanRefusal>(refusal.PlanBindingRefusal).Kind);
    }
}
