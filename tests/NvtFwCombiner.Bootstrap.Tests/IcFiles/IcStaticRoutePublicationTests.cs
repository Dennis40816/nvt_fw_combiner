// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires complete source publication parity without treating a typed refusal as a pass.</summary>
public sealed partial class IcStaticRoutePublicationTests(IcCatalogBaselineFixture fixture, ITestOutputHelper output)
    : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>A route absent from the exact canonical publication has a stable typed refusal.</summary>
    [Fact]
    public void RouteOutsidePublishedSetCannotCompile()
    {
        CapabilityRouteIdentity identity = new("NT-SYNTHETIC", ExperienceIds.StandardMerge, "selector-free", "undeclared-map");
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            source.ReadCompiledRoute(identity)).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal($"Routes[{identity.RouteId}].CanonicalPublication", refusal.Fact);
    }

    /// <summary>The declared DP/TP preservation proof admits this route without an equality binding.</summary>
    [Fact]
    public void DeclaredStandardPreservationNeedsNoEqualityBinding()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        IcCatalogRouteFacts facts = Assert.IsType<BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Available>(
            source.ReadRuntimeSelections(PreservedIntegrityIdentity())).Value;

        Assert.Equal(ExperienceIds.StandardMerge, facts.Axes.WorkflowId);
        Assert.Equal("preserve", Assert.Single(Assert.Single(facts.Selections).Layout.Integrity,
            static integrity => integrity.Id == "header-crc").Kind);
    }

    private static SortedDictionary<string, object?> ProductValues(CanonicalCompiledRoute route)
    {
        CompiledComposition composition = route.Composition;
        V2CompiledCompositionDetails details = composition.V2Details;
        IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(details.Provenance.Context, exactMatch: false);
        return new SortedDictionary<string, object?>(StringComparer.Ordinal)
        {
            ["Identity.Tree"] = details.Provenance.IcIdentity,
            ["Identity.Receipt"] = details.Provenance.IcIdentity?.Receipt.ReceiptSha256,
            ["Composition.CompilationFingerprint"] = composition.CompilationFingerprint,
            ["CapabilityFingerprint"] = route.CapabilityFingerprint,
            ["Composition.Plan"] = composition.Plan,
            ["Composition.Eligibility"] = composition.Eligibility,
            ["Composition.ProfileId"] = details.ProfileId,
            ["Composition.ProfileVersion"] = details.ProfileVersion,
            ["Composition.ExperienceId"] = details.ExperienceId,
            ["Composition.Kind"] = details.CompositionKind,
            ["Composition.InputContract"] = details.InputContract,
            ["Composition.AccessContract"] = details.RegionAccessContract,
            ["Composition.Naming"] = details.OutputNamingRequirement,
            ["Composition.IcNumberInputMode"] = details.IcNumberInputMode,
            ["Composition.AdditionalDeliveries"] = details.AdditionalDeliveries,
            ["Composition.Ab"] = details.Ab,
            ["Composition.Promotion"] = details.Provenance.Promotion,
            ["Composition.Evidence"] = details.Provenance.ProfileEvidenceRefs,
            ["Composition.Validations"] = details.Provenance.ValidationRequirements,
            ["Composition.RequiredCapabilities"] = details.Provenance.RequiredCapabilities,
            ["Context.ContractFacts"] = details.Provenance.Context.ContractFacts,
            ["Context.MapId"] = context.MapId,
            ["Context.Geometry"] = context.Geometry,
            ["Context.CapacityBytes"] = context.CapacityBytes,
            ["Context.MemberId"] = context.MemberId,
            ["Context.ModeId"] = context.ModeId,
            ["Context.DisplayName"] = context.DisplayName,
            ["Context.TopologyRequirement"] = context.TopologyRequirement,
            ["Context.TopologySelection"] = context.TopologySelection,
            ["Context.SourceEnvelope"] = context.SourceEnvelope,
            ["Context.Banks"] = context.BankInstances,
            ["Context.ConditionalProcessor"] = context.AllowsConditionalProcessor,
            ["Context.ProcessorWriteViews"] = context.ProcessorWriteViewIds,
            ["Context.NvtEndFlag"] = context.NvtEndFlagResolution,
            ["Context.ResolvedMetadata"] = context.ResolvedMetadataStructures,
            ["Context.BankReference"] = context.BankReference,
            ["Metadata.ProfileId"] = route.MetadataPlan.SourceIdentity?.ProfileId,
            ["Metadata.ProfileVersion"] = route.MetadataPlan.SourceIdentity?.ProfileVersion,
            ["Metadata.Entries"] = MetadataValues(route.MetadataPlan),
            ["Metadata.ReportProjections"] = route.MetadataPlan.ReportProjections,
        };
    }

    internal static List<SortedDictionary<string, object?>> MetadataValues(MetadataPlanDefinition plan)
    {
        return [.. plan.Entries.Select(static entry => new SortedDictionary<string, object?>(StringComparer.Ordinal)
        {
            ["BindingId"] = entry.BindingId,
            ["SpaceId"] = entry.SpaceId,
            ["SlotId"] = entry.SlotId,
            ["MapId"] = entry.ImageMap.MapId,
            ["MemberId"] = entry.MemberId,
            ["StructureId"] = entry.StructureDefinition.StructureId,
            ["ArtifactBindingId"] = entry.StructureDefinition.ArtifactBindingId,
            ["Definition"] = entry.StructureDefinition.Definition,
            ["TypedDefinition"] = entry.StructureDefinition.Definition.TypedDefinition,
            ["Locator"] = entry.StructureDefinition.Locator,
            ["Targets"] = entry.TargetReferences,
            ["Purposes"] = entry.Purposes,
            ["Evidence"] = entry.EvidenceRefs,
        })];
    }

    private static CapabilityRouteIdentity PreservedIntegrityIdentity()
    {
        return new("NT51950", ExperienceIds.StandardMerge, "selector-free", "nt51950-standard-merge-512k");
    }

    private static CapabilityRouteIdentity StandardIdentity()
    {
        return new("NT51919", ExperienceIds.StandardMerge, "selector-free", "nt51919-standard-merge-256k");
    }

    internal static string RefusalDescription<T>(BuiltInFirmwareSourceResult<T> result)
    {
        return result is BuiltInFirmwareSourceResult<T>.Refused refused
            ? $"{refused.Refusal.Kind}: {refused.Refusal.Fact}; {refused.Refusal.IcError}; {refused.Refusal.PlanBindingRefusal}"
            : "available";
    }
    /// <summary>A preserved selection needs no equality exception and does not consume a foreign snapshot proof.</summary>
    [Fact]
    public void PreservedSelectionDoesNotConsumeForeignSnapshotProof()
    {
        CapabilityRouteIdentity identity = PreservedIntegrityIdentity();
        IcBuiltInFirmwareSource producer = new(BuiltInIcTreeSource.Instance);
        IcBuiltInFirmwareSource consumer = new(BuiltInIcTreeSource.Instance);
        IcPublishedPlanBinding binding = BindPublishedPlan(producer, identity, StandardRequest(identity));

        IcCatalogRouteFacts facts = Assert.IsType<BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Available>(
            consumer.ReadRuntimeSelections(identity, [binding])).Value;

        IcCatalogSelectedFacts selection = Assert.Single(facts.Selections);
        Assert.False(binding.MatchesExact(identity.RouteId, selection));
        Assert.Equal("preserve", Assert.Single(selection.Layout.Integrity,
            static integrity => integrity.Id == "header-crc").Kind);
    }

    private static IcPublishedPlanBinding BindPublishedPlan(
        IcBuiltInFirmwareSource source, CapabilityRouteIdentity identity, IcRuleCompileRequest request)
    {
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, selection, request)).Value;
        return Assert.IsType<IcPublishedPlanBinding>(IcPublishedPlanBinding.Admit(
            row, declaration, compiled.Plan, selection.Facts, catalog).Binding);
    }

    private static IcRuleCompileRequest StandardRequest(CapabilityRouteIdentity identity)
    {
        CompiledComposition composition = new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance).Compilation
            .CompileMapBoundPublication(identity, null, [], null, identity.MapVariant, null, declarationOnly: true).Require().Composition;
        return new([.. composition.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);
    }
}
