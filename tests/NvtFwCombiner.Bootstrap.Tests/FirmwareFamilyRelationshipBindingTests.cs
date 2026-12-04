using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Issue #177 deployed-bundle evidence for explicit family relationships and
/// one canonical DPCMI definition identity.
/// </summary>
public sealed class FirmwareFamilyRelationshipBindingTests
{
    private static readonly IBuiltInFirmwareSource MetadataSource = CompositionHostServices.CreateBuiltInFirmwareSource();
    /// <summary>NT51919/29/32 resolve one perfect-like family map and one DPCMI definition.</summary>
    [Fact]
    public void Nt51919Nt51929Nt51932UseOnePerfectLikeFamily()
    {
        MetadataPlanDefinition nt51919 = CreateFullImagePlan("NT51919");
        MetadataPlanDefinition nt51929 = CreateFullImagePlan("NT51929");
        MetadataPlanDefinition nt51932 = CreateFullImagePlan("NT51932");
        FirmwareFamilyResolutionDefinition family =
            Assert.Single(nt51929.Entries).FamilyDefinition;
        PerfectFamilyRelationship relationship =
            Assert.IsType<PerfectFamilyRelationship>(
                Assert.Single(family.FamilyRelationships));

        Assert.Same(family, Assert.Single(nt51919.Entries).FamilyDefinition);
        Assert.Same(family, Assert.Single(nt51932.Entries).FamilyDefinition);
        Assert.Equal(
            ["NT51919", "NT51929", "NT51932"],
            relationship.MemberIds);
        FirmwareImageMap map = Assert.Single(family.ImageMaps);
        Assert.Equal(
            "nt51919-nt51929-nt51932-perfect-map-256k",
            map.MapId);
        Assert.Equal(
            relationship.MemberIds,
            map.Applicability.MemberIds);
        Assert.Same(
            Assert.Single(nt51929.Entries).StructureDefinition.Definition,
            Assert.Single(nt51919.Entries).StructureDefinition.Definition);
        Assert.Same(
            Assert.Single(nt51929.Entries).StructureDefinition.Definition,
            Assert.Single(nt51932.Entries).StructureDefinition.Definition);
    }

    /// <summary>
    /// NT51927/28 share only Initial Code and TP; NT51928 LDC remains outside
    /// both partial relationships.
    /// </summary>
    [Theory]
    [InlineData("NT51927")]
    [InlineData("NT51928")]
    public void Nt51927Nt51928RelationshipsRemainFactScoped(string icId)
    {
        MetadataPlanDefinition plan = CreateStandardMergePlan(icId);
        FirmwareFamilyResolutionDefinition family =
            plan.Entries[0].FamilyDefinition;
        PerfectFamilyRelationship perfect = Assert.Single(
            family.FamilyRelationships.OfType<PerfectFamilyRelationship>());
        SharedFactRelationship initialCode = Assert.Single(
            family.FamilyRelationships.OfType<SharedFactRelationship>(),
            static relationship =>
                relationship.Role == FirmwareSharedFactRole.InitialCodeShared);
        SharedFactRelationship tp = Assert.Single(
            family.FamilyRelationships.OfType<SharedFactRelationship>(),
            static relationship =>
                relationship.Role == FirmwareSharedFactRole.TpShared);

        Assert.Equal(["NT51917", "NT51927"], perfect.MemberIds);
        Assert.Equal(["NT51917", "NT51927", "NT51928"], initialCode.MemberIds);
        string[] expectedInitialCodeMaps = icId == "NT51928"
            ? [
                "nt51927-standard-merge-256k",
                "nt51928-standard-merge-256k",
                "nt51928-standard-merge-512k",
            ]
            : [
                "nt51927-standard-merge-256k",
                "nt51928-standard-merge-512k",
            ];
        Assert.Equal(
            expectedInitialCodeMaps,
            initialCode.ApplicableMaps.Select(static map => map.MapId));
        Assert.Equal(
            [
                (FirmwareSharedFactKind.Region, "dp-code"),
            ],
            initialCode.SharedFactReferences.Select(static reference =>
                (reference.Kind, reference.FactId)));
        AssertSharedRegionIdentity(initialCode, "dp-code");
        Assert.Equal(["NT51917", "NT51927", "NT51928"], tp.MemberIds);
        Assert.Equal(
            [
                (FirmwareSharedFactKind.Region, "tp-code"),
            ],
            tp.SharedFactReferences.Select(static reference =>
                (reference.Kind, reference.FactId)));
        AssertSharedRegionIdentity(tp, "tp-code");
        Assert.DoesNotContain(
            family.FamilyRelationships
                .OfType<SharedFactRelationship>()
                .SelectMany(static relationship => relationship.SharedFactReferences),
            static reference =>
                reference.Kind == FirmwareSharedFactKind.Region &&
                StringComparer.Ordinal.Equals(reference.FactId, "ldc-code"));

        Assert.DoesNotContain(
            family.FamilyRelationships
                .OfType<SharedFactRelationship>()
                .SelectMany(static relationship => relationship.SharedFactReferences),
            static reference =>
                reference.Kind == FirmwareSharedFactKind.MetadataDefinition &&
                (StringComparer.Ordinal.Equals(
                     reference.FactId,
                     DpcmiMetadataContract.StructureId) ||
                 StringComparer.Ordinal.Equals(
                     reference.FactId,
                     "firmware-config-general-parameters")));
        Assert.Contains(
            plan.Entries,
            static entry => StringComparer.Ordinal.Equals(
                entry.StructureDefinition.Definition.DefinitionId,
                "firmware-config-general-parameters"));
        Assert.Contains(
            plan.Entries,
            static entry => StringComparer.Ordinal.Equals(
                entry.StructureDefinition.Definition.DefinitionId,
                DpcmiMetadataContract.StructureId));
    }

    /// <summary>Perfect-family Standard Merge members expose the same canonical metadata definitions.</summary>
    [Fact]
    public void Nt51917Nt51927StandardMergeExposeTheSameMetadataDefinitions()
    {
        MetadataPlanDefinition nt51917 = CreateStandardMergePlan("NT51917");
        MetadataPlanDefinition nt51927 = CreateStandardMergePlan("NT51927");

        Assert.Equal(
            [
                DpcmiMetadataContract.StructureId,
                "firmware-config-general-parameters",
                "nt51927-927-tp-flash-header",
                "tp-svn",
            ],
            nt51917.Entries
                .Select(static entry => entry.StructureDefinition.Definition.DefinitionId)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal));
        Assert.Equal(
            nt51927.Entries
                .Select(static entry => entry.StructureDefinition.Definition.DefinitionId)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
            nt51917.Entries
                .Select(static entry => entry.StructureDefinition.Definition.DefinitionId)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal));
        Assert.All(
            nt51917.Entries
                .Select(static entry => entry.StructureDefinition.Definition)
                .Distinct(),
            definition => Assert.Same(
                nt51927.Entries
                    .Select(static entry => entry.StructureDefinition.Definition)
                    .Distinct()
                    .Single(candidate =>
                    StringComparer.Ordinal.Equals(
                        candidate.DefinitionId,
                        definition.DefinitionId)),
                definition));
    }

    /// <summary>NT51950/51 declare TP sharing without importing DP/topology/AB facts.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void Nt51950Nt51951RelationshipIsTpOnly(string icId)
    {
        MetadataPlanDefinition plan = CreateStandardMergePlan(icId);
        SharedFactRelationship relationship =
            Assert.IsType<SharedFactRelationship>(
                Assert.Single(
                    plan.Entries[0].FamilyDefinition.FamilyRelationships));

        Assert.Equal(FirmwareSharedFactRole.TpShared, relationship.Role);
        Assert.Equal(["NT51950", "NT51951"], relationship.MemberIds);
        Assert.Equal(
            [
                "nt51950-standard-merge-1024k",
                "nt51950-standard-merge-256k",
                "nt51950-standard-merge-512k",
                "nt51951-standard-merge-1024k",
                "nt51951-standard-merge-256k",
                "nt51951-standard-merge-512k",
            ],
            relationship.ApplicableMaps.Select(static map => map.MapId));
        Assert.Equal(
            [
                (FirmwareSharedFactKind.Region, "tp-overlay"),
            ],
            relationship.SharedFactReferences.Select(static reference =>
                (reference.Kind, reference.FactId)));
        AssertSharedRegionIdentity(relationship, "tp-overlay");
        Assert.DoesNotContain(
            relationship.SharedFactReferences,
            static reference =>
                reference.Kind == FirmwareSharedFactKind.MetadataDefinition &&
                (StringComparer.Ordinal.Equals(
                     reference.FactId,
                     DpcmiMetadataContract.StructureId) ||
                 StringComparer.Ordinal.Equals(
                     reference.FactId,
                     "firmware-config-general-parameters")));
    }

    /// <summary>DP inline members share their retained catalog; reference consumers share the neutral provider at exact locators.</summary>
    [Theory]
    [InlineData("NT51917", 0x3C01C)]
    [InlineData("NT51919", 0x401A)]
    [InlineData("NT51923", 0x3E014)]
    [InlineData("NT51926", 0x3E014)]
    [InlineData("NT51927", 0x3C01C)]
    [InlineData("NT51928", 0x3C01C)]
    [InlineData("NT51929", 0x401A)]
    [InlineData("NT51932", 0x401A)]
    public void FullImageAndStandardViewsReuseTheirDeclaredDpcmiProvider(
        string icId,
        long expectedOffset)
    {
        FirmwareMetadataStructureDefinition provider;
        if (icId is "NT51919" or "NT51929" or "NT51932")
        {
            provider = Assert.Single(CreateFullImagePlan("NT51929").Entries).StructureDefinition.Definition;
        }
        else
        {
            BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> resolved = MetadataSource.ResolveMetadataDefinition(
                new FirmwareMetadataStructureDefinitionReferenceDocument(
                    "nt51929-nt51932", "1.4.0",
                    BuiltInIcTreeSource.Instance.Capture().Capture!.Identity.TreeDigest,
                    DpcmiMetadataContract.StructureId));
            provider = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available>(resolved).Value;
        }
        MetadataPlanEntry candidate = Assert.Single(
            (icId == "NT51928"
                ? CreateIcStandardMergePlan(icId)
                : CreateFullImagePlan(icId)).Entries,
            static entry => StringComparer.Ordinal.Equals(
                entry.StructureDefinition.StructureId,
                DpcmiMetadataContract.StructureId));
        FirmwareRegionRelativeLocator locator =
            Assert.IsType<FirmwareRegionRelativeLocator>(
                candidate.StructureDefinition.Locator);
        FirmwareRegion baseRegion =
            candidate.ImageMap.Regions.Single(region =>
                StringComparer.Ordinal.Equals(
                    region.RegionId,
                    locator.RegionId));

        Assert.Same(
            provider,
            candidate.StructureDefinition.Definition);
        Assert.Equal(
            expectedOffset,
            baseRegion.Range.Start + locator.Offset);
    }

    private static void AssertSharedRegionIdentity(
        SharedFactRelationship relationship,
        string regionId)
    {
        FirmwareRegion sharedRegion = Assert.IsType<FirmwareRegion>(
            Assert.Single(
                relationship.SharedFactReferences,
                reference =>
                    reference.Kind == FirmwareSharedFactKind.Region &&
                    StringComparer.Ordinal.Equals(reference.FactId, regionId))
                .Region);
        Assert.All(
            relationship.ApplicableMaps,
            map => Assert.Same(
                sharedRegion,
                map.Regions.Single(region =>
                    StringComparer.Ordinal.Equals(region.RegionId, regionId))));
    }

    private static MetadataPlanDefinition CreateStandardMergePlan(string icId)
    {
        return CreatePlan(
            BuiltInV2RegistrationRegistry.StandardMergeByIc[icId]);
    }

    private static MetadataPlanDefinition CreateFullImagePlan(string icId)
    {
        return Assert.Single(MetadataSource.CreateFullImageMetadataPlans().Require(), plan =>
            plan.FullImageContext!.MemberId == icId && plan.FullImageContext.View.ImageMap.CapacityBytes == 0x40000);
    }

    private static MetadataPlanDefinition CreateIcStandardMergePlan(string icId)
    {
        CapabilityRouteIdentity identity = Assert.Single(MetadataSource.CreateCatalogBindings().Require().LoadPolicy().Routes,
            route => route.Identity.IcId == icId && route.Identity.WorkflowId == ExperienceIds.StandardMerge).Identity;
        MetadataSource.CreateDynamicCompiler().Require().Compile(identity, 0x80000, null,
            out CompiledComposition? composition, out MetadataPlanDefinition? metadata,
            out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        Assert.NotNull(composition);
        return Assert.IsType<MetadataPlanDefinition>(metadata);
    }

    private static MetadataPlanDefinition CreatePlan(
        BuiltInV2Registration registration)
    {
        IReadOnlyList<long> capacities =
            registration.GetMapCapacities(
                out IReadOnlyList<CompositionIssue> capacityIssues);
        Assert.True(
            capacityIssues.Count == 0,
            string.Join(
                Environment.NewLine,
                capacityIssues.Select(static issue =>
                    $"{issue.Code}: {issue.Message}")));
        Assert.NotEmpty(capacities);
        long capacity = capacities[0];
        registration.TryCompile(
            capacity,
            out CompiledComposition? composition,
            out IReadOnlyList<CompositionIssue> issues);
        Assert.True(
            issues.Count == 0,
            string.Join(
                Environment.NewLine,
                issues.Select(static issue =>
                    $"{issue.Code}: {issue.Message}")));
        CompiledComposition compiled =
            Assert.IsType<CompiledComposition>(composition);
        return registration.CreateMetadataPlan(compiled);
    }
}
