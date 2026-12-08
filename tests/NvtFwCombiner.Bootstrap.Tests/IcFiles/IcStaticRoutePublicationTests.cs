// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires complete source publication parity without treating a typed refusal as a pass.</summary>
public sealed partial class IcStaticRoutePublicationTests(IcCatalogBaselineFixture fixture, ITestOutputHelper output)
    : IClassFixture<IcCatalogBaselineFixture>
{
    // ADR 0087/0088 replace source custody and its compilation identity only.
    // No operation, validation, metadata value or policy decision is omitted.
    private static readonly ImmutableArray<string> AllowedIdentityDifferences =
        ["Identity.Tree", "Identity.Receipt", "Composition.CompilationFingerprint"];

    /// <summary>Every fixed declaration retains all V2 product values, including the dynamic Perfect AB selections.</summary>
    [Theory]
    [InlineData("NT51917", ExperienceIds.StandardMerge, "nt51927-standard-merge-256k")]
    [InlineData("NT51919", ExperienceIds.StandardMerge, "nt51919-standard-merge-256k")]
    [InlineData("NT51923", ExperienceIds.StandardMerge, "nt51923-standard-merge-256k")]
    [InlineData("NT51926", ExperienceIds.StandardMerge, "nt51926-standard-merge-256k")]
    [InlineData("NT51927", ExperienceIds.StandardMerge, "nt51927-standard-merge-256k")]
    [InlineData("NT51929", ExperienceIds.StandardMerge, "nt51929-standard-merge-256k")]
    [InlineData("NT51932", ExperienceIds.StandardMerge, "nt51932-standard-merge-256k")]
    [InlineData("NT51919", ExperienceIds.AbMerge, "nt51919-ab-merge-512k")]
    [InlineData("NT51929", ExperienceIds.AbMerge, "nt51929-ab-merge-512k")]
    [InlineData("NT51932", ExperienceIds.AbMerge, "nt51932-ab-merge-512k")]
    public void FixedSelectionRetainsCompleteV2Product(string icId, string workflow, string mapId)
    {
        CapabilityRouteIdentity identity = new(icId, workflow, "selector-free", mapId);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = workflow == ExperienceIds.AbMerge
            ? new IcBuiltInFirmwareRouteCompilation(source).CompileMapBoundPublication(
                identity, null, [], null, identity.MapVariant, null, declarationOnly: true)
            : source.ReadCompiledRoute(identity);

        Assert.True(result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available,
            $"{identity.RouteId} | Product | {RefusalDescription(result)}");
        CanonicalCompiledRoute expected = CanonicalCompiledRouteInventory.Resolve(identity);
        CanonicalCompiledRoute actual = result.Require();
        _ = Assert.IsType<IcPhysicalMapCompilationContext>(actual.Composition.V2Details.Provenance.Context);
        Assert.NotNull(actual.Composition.V2Details.Provenance.IcIdentity);
        Assert.Equal(actual.Composition.V2Details.Provenance.IcIdentity, actual.MetadataPlan.SourceIdentity?.IcIdentity);
        List<PlanDifference> differences = ProductDifferences(identity, expected, actual);
        CanonicalCapabilityPolicyRoute expectedPolicy = fixture.Policy.Routes.First(route => route.Identity == identity);
        CanonicalCapabilityPolicyRoute actualPolicy = source.CreateCatalogBindings().Require().LoadPolicy().Routes
            .First(route => route.Identity == identity);
        differences.AddRange(IcContractStructuralComparer.AllDifferences(expectedPolicy, actualPolicy, "Policy"));
        output.WriteLine($"{identity.RouteId} | differences={differences.Count}");
        if (workflow == ExperienceIds.StandardMerge && icId is "NT51917" or "NT51923" or "NT51926" or "NT51927")
        {
            FirmwareImageMap map = expected.Composition.V2Details.Provenance.ResolvedMap.ImageMap;
            FirmwareMetadataStructure[] amended = [.. expected.MetadataPlan.Entries.Select(entry =>
                IcMetadataComparisonFixture.ApplyFixedEndFlagAmendment(map, entry.StructureDefinition))];
            FirmwareNvtEndFlag declaration = Assert.IsType<FirmwareNvtEndFlag>(FirmwareNvtEndFlag.FromStructures(amended, map));
            FirmwareNvtEndFlagResolution retained = expected.Composition.V2Details.Provenance.ResolvedMap.NvtEndFlagResolution;
            Assert.True(retained.Succeeded);
            Assert.True(retained.UsesLegacyCompatibilityRead);
            Assert.Null(retained.EndFlag);
            List<PlanDifference> declaredDifferences =
            [
                .. IcContractStructuralComparer.AllDifferences(null, declaration, "Context.NvtEndFlag.EndFlag"),
                .. IcContractStructuralComparer.AllDifferences(true, false, "Context.NvtEndFlag.UsesLegacyCompatibilityRead"),
                .. expected.MetadataPlan.Entries.Zip(amended).SelectMany(pair =>
                    IcMetadataStructuralComparer.Differences(pair.First.StructureDefinition, pair.Second)
                        .Select(field => new PlanDifference($"Metadata.Entries[{pair.First.BindingId}].{field}", null, null))),
            ];
            Assert.Equivalent(declaredDifferences, differences, strict: true);
        }
        else
        {
            Assert.Empty(differences);
        }
    }

    /// <summary>IC source classification must equal the existing V2 source on all 94 published routes.</summary>
    [Fact]
    public void StaticAndDynamicCensusMatchesV2Declarations()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        BuiltInFirmwareCatalogBindings bindings = source.CreateCatalogBindings().Require();
        CapabilityRouteIdentity[] routes = [.. fixture.Policy.Routes.Select(static route => route.Identity)];

        List<string> differences = CensusDifferences(bindings, routes);

        Assert.Equal(94, routes.Length);
        Assert.Empty(differences);
    }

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

    /// <summary>A caller cannot substitute another fingerprint for the source's declared accepted plan.</summary>
    [Fact]
    public void ChangedPlanFingerprintCannotAcquireBinding()
    {
        CapabilityRouteIdentity identity = StandardIdentity();
        IcCatalogSelectionDeclaration declaration = StandardDeclaration() with { V2PlanFingerprint = new string('0', 64) };
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused>(
            source.CompilePublishedPlanBinding(identity, declaration, StandardRequest(identity))).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal($"Routes[{identity.RouteId}].ExactSelection", refusal.Fact);
    }

    /// <summary>A preserved selection needs no equality exception and does not consume a foreign snapshot proof.</summary>
    [Fact]
    public void PreservedSelectionDoesNotConsumeForeignSnapshotProof()
    {
        CapabilityRouteIdentity identity = PreservedIntegrityIdentity();
        IcBuiltInFirmwareSource producer = new(BuiltInIcTreeSource.Instance);
        IcBuiltInFirmwareSource consumer = new(BuiltInIcTreeSource.Instance);
        IcPublishedPlanBinding binding = producer.CompilePublishedPlanBinding(identity, fixture.Catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId).Publication.Selections[0], StandardRequest(identity)).Require();

        IcCatalogRouteFacts facts = Assert.IsType<BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Available>(
            consumer.ReadRuntimeSelections(identity, [binding])).Value;

        IcCatalogSelectedFacts selection = Assert.Single(facts.Selections);
        Assert.False(binding.MatchesExact(identity.RouteId, selection));
        Assert.Equal("preserve", Assert.Single(selection.Layout.Integrity,
            static integrity => integrity.Id == "header-crc").Kind);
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

    /// <summary>Equal byte counts cannot hide a changed metadata mask or assertion value.</summary>
    [Fact]
    public void CompleteValueComparerDetectsEqualLengthByteChanges()
    {
        FirmwareMetadataBytes expected = new([0x01, 0x02]);
        FirmwareMetadataBytes actual = new([0x01, 0x03]);

        PlanDifference difference = Assert.Single(IcContractStructuralComparer.AllDifferences(expected, actual, "Metadata.Mask"));

        Assert.Equal("Metadata.Mask", difference.Path);
    }

    /// <summary>Public memory spans compare their complete content, including equal-length changes.</summary>
    [Fact]
    public void CompleteValueComparerReadsPublicMemorySpanContent()
    {
        ReadOnlyMemory<byte> expected = new([0x01, 0x02]);
        ReadOnlyMemory<byte> equal = new([0x01, 0x02]);
        ReadOnlyMemory<byte> changed = new([0x01, 0x03]);

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, equal, "Patch"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, equal, "Patch"));
        Assert.Equal("Patch.Span[1]", IcContractStructuralComparer.FirstDifference(expected, changed, "Patch")?.Path);
        Assert.Equal("Patch.Span[1]", Assert.Single(
            IcContractStructuralComparer.AllDifferences(expected, changed, "Patch")).Path);
    }

    /// <summary>Changing a declared selection axis or fact cannot reuse its accepted plan declaration.</summary>
    [Theory]
    [InlineData("layout")]
    [InlineData("binding")]
    [InlineData("plan")]
    [InlineData("fact")]
    public void ChangedSelectionCannotAcquireBinding(string changed)
    {
        CapabilityRouteIdentity identity = StandardIdentity();
        IcCatalogSelectionDeclaration declaration = StandardDeclaration();
        IcCatalogSelectionDeclaration candidate = changed switch
        {
            "layout" => declaration with { LayoutId = "undeclared-layout" },
            "binding" => declaration with { BindingId = "undeclared-binding" },
            "plan" => declaration with { PlanId = "undeclared-plan" },
            "fact" => declaration with { Facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(2)) },
            _ => throw new ArgumentException("Unknown changed selection component.", nameof(changed)),
        };
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused>(
            source.CompilePublishedPlanBinding(identity, candidate, StandardRequest(identity))).Refusal;

        Assert.Equal($"Routes[{identity.RouteId}].ExactSelection", refusal.Fact);
    }

    private List<string> CensusDifferences(BuiltInFirmwareCatalogBindings bindings, CapabilityRouteIdentity[] routes)
    {
        List<string> differences = [];
        foreach (CapabilityRouteIdentity identity in routes)
        {
            bool expected = CanonicalDynamicRouteInventory.IsDynamic(identity);
            bool actual;
            try
            {
                actual = bindings.IsDynamicRoute(identity);
            }
            catch (InvalidDataException exception)
            {
                string refusal = $"{identity.RouteId} | IsDynamic | V2={expected}, IC refused: {exception.Message}";
                output.WriteLine(refusal);
                differences.Add(refusal);
                continue;
            }
            output.WriteLine($"{identity.RouteId} | IC dynamic={actual} | V2 dynamic={expected}");
            if (actual != expected)
            {
                differences.Add($"{identity.RouteId} | IsDynamic | V2={expected}, IC={actual}");
            }
        }
        return differences;
    }

    private List<PlanDifference> ProductDifferences(CapabilityRouteIdentity identity, CanonicalCompiledRoute expected, CanonicalCompiledRoute actual)
    {
        SortedDictionary<string, object?> left = ProductValues(expected);
        SortedDictionary<string, object?> right = ProductValues(actual);
        List<PlanDifference> differences = [];
        foreach ((string field, object? expectedValue) in left)
        {
            if (field == "CapabilityFingerprint")
            {
                V2CompiledCompositionDetails details = expected.Composition.V2Details;
                string expectedFingerprint = CapabilityDefinitionFingerprint.Compute(identity, details.ProfileId, details.ProfileVersion,
                    details.Provenance.Bundle.ContentHash, [identity.MapVariant], CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
                    details.InputContract.SelectionGroups.SelectMany(static group => group.MemberSlotIds));
                differences.AddRange(IcContractStructuralComparer.AllDifferences(expectedFingerprint, expectedValue, "V2." + field));
                differences.AddRange(IcContractStructuralComparer.AllDifferences(
                    IcBuiltInFirmwarePublication.ComputeMapBoundFingerprint(identity, actual.Composition), right[field], "IC." + field));
            }
            else if (!AllowedIdentityDifferences.Contains(field, StringComparer.Ordinal))
            {
                differences.AddRange(IcContractStructuralComparer.AllDifferences(expectedValue, right[field], field));
            }
        }
        foreach (PlanDifference difference in differences)
        {
            output.WriteLine($"{difference.Path} | V2={difference.Expected} | IC={difference.Actual}");
        }
        foreach ((MetadataPlanEntry leftEntry, MetadataPlanEntry rightEntry) in expected.MetadataPlan.Entries.Zip(actual.MetadataPlan.Entries))
        {
            foreach (string field in IcMetadataStructuralComparer.Differences(leftEntry.StructureDefinition, rightEntry.StructureDefinition))
            {
                string path = $"Metadata.Entries[{leftEntry.BindingId}].{field}";
                output.WriteLine(path);
                differences.Add(new PlanDifference(path, null, null));
            }
        }
        return differences;
    }

    private static SortedDictionary<string, object?> ProductValues(CanonicalCompiledRoute route)
    {
        CompiledComposition composition = route.Composition;
        V2CompiledCompositionDetails details = composition.V2Details;
        IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(details.Provenance.Context, exactMatch: false);
        return new SortedDictionary<string, object?>(StringComparer.Ordinal)
        {
            ["Identity.Tree"] = details.Provenance.IcIdentity,
            ["Identity.Receipt"] = details.Provenance.IcIdentity?.ReceiptSha256,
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

    private IcCatalogSelectionDeclaration StandardDeclaration()
    {
        return fixture.Catalog.PublishedRoutes.First(route => route.RouteId == StandardIdentity().RouteId).Publication.Selections[0];
    }

    private static CapabilityRouteIdentity PreservedIntegrityIdentity()
    {
        return new("NT51950", ExperienceIds.StandardMerge, "selector-free", "nt51950-standard-merge-512k");
    }

    private static CapabilityRouteIdentity StandardIdentity()
    {
        return new("NT51919", ExperienceIds.StandardMerge, "selector-free", "nt51919-standard-merge-256k");
    }

    private static IcRuleCompileRequest StandardRequest(CapabilityRouteIdentity identity)
    {
        CompiledComposition composition = CanonicalCompiledRouteInventory.Resolve(identity).Composition;
        return new([.. composition.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);
    }

    internal static string RefusalDescription<T>(BuiltInFirmwareSourceResult<T> result)
    {
        return result is BuiltInFirmwareSourceResult<T>.Refused refused
            ? $"{refused.Refusal.Kind}: {refused.Refusal.Fact}; {refused.Refusal.IcError}; {refused.Refusal.PlanBindingRefusal}"
            : "available";
    }
}
