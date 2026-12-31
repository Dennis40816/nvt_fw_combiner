using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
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
            Assert.Single(nt51929.Entries).FamilySource!;
        PerfectFamilyRelationship relationship =
            Assert.IsType<PerfectFamilyRelationship>(
                Assert.Single(family.FamilyRelationships));

        Assert.Same(family, Assert.Single(nt51919.Entries).FamilySource);
        Assert.Same(family, Assert.Single(nt51932.Entries).FamilySource);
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
            string treeDigest = BuiltInIcTreeSource.Instance.Capture().Capture!.Identity.TreeDigest;
            provider = Assert.Single(((IcBuiltInFirmwareSource)MetadataSource).ReadMetadataFamilies().Require()
                .Where(item => item.Declaration.MetadataProvider && item.Family.FamilyId == "nt51929-nt51932" &&
                    item.Family.FamilyVersion == "1.4.0" && item.Family.FamilyContentHash == treeDigest)
                .SelectMany(static item => item.Family.MetadataSets).SelectMany(static set => set.Structures)
                .Select(static structure => structure.Definition)
                .Where(static definition => definition.DefinitionId == DpcmiMetadataContract.StructureId)
                .Distinct<FirmwareMetadataStructureDefinition>(ReferenceEqualityComparer.Instance));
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

}
