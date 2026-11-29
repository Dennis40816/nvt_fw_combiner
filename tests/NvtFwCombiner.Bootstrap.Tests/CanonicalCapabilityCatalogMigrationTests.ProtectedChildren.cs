using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Bundles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Built-in protected-child reachability and compatibility evidence.</summary>
public sealed partial class CanonicalCapabilityCatalogMigrationTests
{
    /// <summary>Pins registered map variants with protected descendants beneath an explicit profile grant.</summary>
    [Fact]
    public void BuiltInExplicitTargetsWithProtectedChildrenRemainAnAuditedInventory()
    {
        string[] routes = ProtectedExplicitRoutes();

        Assert.Equal(
        [
            "ab-merge|NT51919|nt51919-ab-merge-alias|nt51919-ab-merge-512k",
            "ab-merge|NT51929|nt51929-ab-merge|nt51929-ab-merge-512k",
            "ab-merge|NT51932|nt51932-ab-merge|nt51932-ab-merge-512k",
            "ab-merge|NT51950|nt51950-ab-merge-cascade|nt51950-ab-merge-1024k",
            "ab-merge|NT51950|nt51950-ab-merge|nt51950-ab-merge-512k",
            "ab-merge|NT51951|nt51951-ab-merge|nt51951-ab-merge-1024k",
            "standard-merge|NT51950|nt51950-standard-merge-dp-perspective|nt51950-standard-merge-1024k",
            "standard-merge|NT51950|nt51950-standard-merge-dp-perspective|nt51950-standard-merge-256k",
            "standard-merge|NT51950|nt51950-standard-merge-dp-perspective|nt51950-standard-merge-512k",
            "standard-merge|NT51951|nt51951-standard-merge-dp-perspective|nt51951-standard-merge-1024k",
            "standard-merge|NT51951|nt51951-standard-merge-dp-perspective|nt51951-standard-merge-256k",
            "standard-merge|NT51951|nt51951-standard-merge-dp-perspective|nt51951-standard-merge-512k",
        ], routes);
    }

    /// <summary>A real AB seed is deliberately authorized across forbidden DP children by its parent grant.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void BuiltInAbSeedCurrentlyCoversForbiddenChildren(string icId)
    {
        BuiltInV2Registration registration = Assert.Single(BuiltInV2RegistrationRegistry.AbMerge,
            candidate => candidate.IcId == icId);
        registration.TryCompile(0x80000, requestedTopology: null, [],
            out CompiledComposition? compiled, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        CompiledComposition composition = Assert.IsType<CompiledComposition>(compiled);
        FirmwareImageMap map = composition.V2Details.Provenance.ResolvedMap.ImageMap;
        CompositionOperation seed = Assert.Single(composition.Plan.OrderedOperations,
            static operation => operation.OperationId == "copy-dp-ab-image");
        FirmwareRegion protectedChild = Assert.Single(map.Regions,
            static region => region.RegionId == "dp-a-before-cmi");
        Dictionary<string, FirmwareRegion> regions = map.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);

        CompiledReadOnlyRange? restriction = composition.V2Details.RegionAccessContract.GetTargetWriteRestriction(
            seed.TargetRange, seed.TargetSpaceId, regions);

        Assert.Equal(CompositionOperationKind.CopyRange, seed.Kind);
        Assert.Equal(new ByteRange(0, 0x80000), seed.TargetRange);
        Assert.Equal(FirmwareWriteConstraint.Forbidden, protectedChild.WriteConstraint);
        Assert.True(seed.TargetRange.Contains(protectedChild.Range));
        Assert.Null(restriction);
    }

    private static string[] ProtectedExplicitRoutes()
    {
        List<string> routes = [];
        foreach (ProfileBundlePackageTrustEntry bundle in BuiltInV2BundleRegistry.TrustIndex.Bundles)
        {
            if (bundle.RuntimeRegistrations.Count == 0)
            {
                continue;
            }
            TrustedProfileBundleCatalog catalog = BuiltInV2BundleRegistry.GetSelectedBundleEvidence(bundle.BundleDirectory).Catalog;
            foreach (ProfileBundleRuntimeRegistration registration in bundle.RuntimeRegistrations)
            {
                TrustedCompositionProfileCatalogEntry entry = Assert.IsType<TrustedCompositionProfileCatalogEntry>(
                    catalog.SelectProfile(registration.ProfileId, registration.ProfileVersion, out IReadOnlyList<CompositionIssue> issues));
                Assert.Empty(issues);
                CompositionProfileDefinition profile = entry.Profile;
                if (profile.Header.MapBinding is not { } binding)
                {
                    continue;
                }
                foreach (FirmwareImageMap map in entry.Family.Family.ImageMaps.Where(map =>
                    binding.MapIds.Contains(map.MapId, StringComparer.Ordinal) &&
                    map.Applicability.MemberIds.Contains(registration.IcId, StringComparer.Ordinal) &&
                    map.Applicability.ModeIds.Contains(registration.WorkflowId, StringComparer.Ordinal)))
                {
                    Dictionary<string, FirmwareRegion> regions = map.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
                    FirmwareRegion[] protectedRegions = [.. map.Regions.Where(region =>
                        region.WriteConstraint == FirmwareWriteConstraint.Forbidden ||
                        profile.RegionAccessRules.Any(rule => rule.RegionId == region.RegionId &&
                            rule.Access is RegionAccessKind.Hidden or RegionAccessKind.ReadOnly))];
                    bool hasProtectedChild = profile.RegionAccessRules.Any(rule =>
                        rule.Access == RegionAccessKind.ExplicitRange &&
                        regions.TryGetValue(rule.RegionId, out FirmwareRegion? parent) &&
                        protectedRegions.Any(child => parent.Range.Length > child.Range.Length &&
                            parent.Range.Contains(child.Range)));
                    if (hasProtectedChild)
                    {
                        routes.Add($"{registration.WorkflowId}|{registration.IcId}|{registration.ProfileId}|{map.MapId}");
                    }
                }
            }
        }
        return [.. routes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }
}
