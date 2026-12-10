using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Decisions 192 and 195 declare the DP complement and CMI positions while preserving AB writes.</summary>
public sealed class Nt51950AbDpRegionTests
{
    private const string BundleHash = "fe29bd3d541565cfce1a72197b83b45787bf84399758aecfe672d72ea8ed29c8";

    /// <summary>Publication pins follow the existing dynamic compiler without changing route decisions.</summary>
    [Fact]
    public void PublishedRoutesPinTheCurrentAbDeclarations()
    {
        CanonicalCapabilityPolicyRoute[] routes = [.. BuiltInCanonicalCapabilityPolicy.Load().Routes.Where(route =>
            route.Identity.IcId is "NT51950" or "NT51951" &&
            (route.Identity.WorkflowId == ExperienceIds.AbMerge ||
             (route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && route.Identity.MapVariant.Contains("-ab-", StringComparison.Ordinal))))];
        Assert.Equal(7, routes.Length);
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolve = CompositionHostServices.CreateBuiltInFirmwareSource()
            .CreateCatalogBindings().Require().CreateDynamicRouteResolver();
        (CanonicalCapabilityPolicyRoute Policy, CanonicalDynamicRoute Current)[] actual =
            [.. routes.Select(route => (route, resolve(route.Identity)))];
        foreach ((CanonicalCapabilityPolicyRoute policy, CanonicalDynamicRoute current) in actual)
        {
            TestContext.Current.TestOutputHelper!.WriteLine(
                $"ROUTE-PIN {policy.Identity.RouteId} {policy.CapabilityFingerprint} {current.CapabilityFingerprint}");
        }
        Assert.All(actual, pair => Assert.Equal(pair.Current.CapabilityFingerprint, pair.Policy.CapabilityFingerprint));
    }

    /// <summary>Every map exposes its exact compiled writes for before/after auditing, including dummy DP.</summary>
    [Theory]
    [InlineData("NT51950", "-desay", "0.2.1", 1, 0x100000, "nt51950-ab-desay-single-1024k", 0x40000,
        "8a7258861296250e5fe2a9e1cfa795466ca87c9caf1297ec40e45c1fc0ac7f17",
        "62992277b1f77af901689a4a23ccaa2f96b5de8e9b9a3f3512f5b84429cef5a4")]
    [InlineData("NT51950", "-desay", "0.2.1", 2, 0x100000, "nt51950-ab-desay-cascade-1024k", 0x40000,
        "807b9324a81e06b75dd4c212bab4758af1b1efb62727a5161e663b0a7f9036f7",
        "c854aa139b0382109b8b6304d69155bbcadf81b07d286e77960b0c414556d0c9")]
    [InlineData("NT51951", "-desay", "0.2.1", 0, 0x100000, "nt51951-ab-desay-1024k", 0x40000,
        "2e705becd9d15977c881cc08e77ed60b6cc925335b66c78ccef4ad70831be16f",
        "705db488b4d8c22b0161f604f72f33cc11e9ac18f851adcf4eb54b3044ae1f87")]
    [InlineData("NT51950", "", "0.8.0", 1, 0x80000, "nt51950-ab-merge-512k", 0x40000,
        "d7c35e1dfd9984564898f4bc540b4c9e9ac2968a1e1b9051e785cf7c29257998",
        "cfbbdc4616d0fa405cc0eb50e578bf71c7c4595b91ec8123c3bbccc41c9a3f38")]
    [InlineData("NT51950", "-cascade", "0.4.0", 2, 0x100000, "nt51950-ab-merge-1024k", 0x80000,
        "98881d9688b20290010b471e47a3eb61bcd057a7e203453aee7b9d734a4c694f",
        "ffee9f8c1a71d0ae5399d3ce09e7b1e43e4c15e0fac525111b6b514bd245dba4")]
    [InlineData("NT51951", "", "0.7.0", 0, 0x100000, "nt51951-ab-merge-1024k", 0x80000,
        "1da492456dd3eaf228a48e7069f5ad67ba109b6c68ca35e21de7b7bf5fab0116",
        "6a13fd2a448d22cc17623eaa327135bdacb18c6f439fcd9c3f67a8ecaa3aae7e")]
    public void CompiledWritesRemainTpOnlyAfterDpInitialization(
        string ic, string suffix, string version, int count, int capacity, string mapId, int bankOffset,
        string normalSha256, string dummySha256)
    {
        using var workspace = TempWorkspace.Create("nfc-ab-dp-range-audit");
        TrustedProfileBundleCatalog catalog = AbMergeCandidateTestSupport.LoadSourceCandidateCatalog(
            workspace, "nt51950-ab-merge", BundleHash);
        ArgumentNullException.ThrowIfNull(ic);
        if (suffix == "-desay")
        {
            V2CompositionPlanCompileResult rejected = catalog.Compile(
                $"{ic.ToLowerInvariant()}-ab-merge{suffix}", version, ic, ExperienceIds.AbMerge, capacity,
                count == 0 ? null : new TopologySelection(count, $"{count} IC", TopologySelectionSource.Requested, "test"), []);
            Assert.False(rejected.IsCompiled);
            Assert.Equal("profile.v2.selection.not-found", Assert.Single(rejected.Issues).Code);
            return;
        }

        foreach (bool dummy in new[] { false, true })
        {
            CompiledComposition composition = Compile(catalog, ic, suffix, version, count, capacity, dummy);
            Assert.Equal(mapId, composition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            CompositionOperation[] overlays = [.. composition.Plan.OrderedOperations.Where(operation =>
                operation.OperationId is "overlay-tpa-into-output" or "overlay-tpb-into-output")];
            Assert.Equal([new ByteRange(0xA000, 0x2D000), new ByteRange(bankOffset + 0xA000, 0x2D000)],
                overlays.Select(operation => operation.TargetRange));
            foreach (CompositionOperation operation in composition.Plan.OrderedOperations.Where(operation =>
                operation.TargetSpaceId == "output-image" && operation.OperationId != "copy-dp-ab-image"))
            {
                Assert.All(operation.DeclaredWriteRanges, range =>
                    Assert.Contains(overlays, overlay => overlay.TargetRange.Contains(range)));
            }

            string audit = JsonSerializer.Serialize(new
            {
                mapId,
                dummy,
                initialization = composition.Plan.OutputInitialization,
                operations = composition.Plan.OrderedOperations.Select(operation => new
                {
                    operation.OperationId,
                    operation.Sequence,
                    operation.Kind,
                    operation.SourceSpaceId,
                    operation.SourceRange,
                    operation.TargetSpaceId,
                    operation.TargetRange,
                    operation.DeclaredWriteRanges,
                    operation.OverlapPolicy,
                    operation.FillByte,
                    operation.PatchBytes,
                    operation.ScalarTransform,
                    ScalarAddend = operation.ScalarTransform?.Addend.ToString(CultureInfo.InvariantCulture),
                    operation.ExternalProcessorInvocation,
                }),
            });
            TestContext.Current.TestOutputHelper!.WriteLine("WRITE-AUDIT " + audit);
            string sha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(audit)));
            TestContext.Current.TestOutputHelper.WriteLine($"WRITE-AUDIT-SHA {mapId} {dummy} {sha256}");
            Assert.Equal(dummy ? dummySha256 : normalSha256, sha256);
        }
    }

    /// <summary>DP images cover every non-TP byte and own CMI without relaxing protected leaf ranges.</summary>
    [Theory]
    [InlineData("NT51950", "-desay", "0.2.1", 1, 0x100000, 0x45016)]
    [InlineData("NT51950", "-desay", "0.2.1", 2, 0x100000, 0x45016)]
    [InlineData("NT51951", "-desay", "0.2.1", 0, 0x100000, 0x45016)]
    [InlineData("NT51950", "", "0.8.0", 1, 0x80000, 0x7B016)]
    [InlineData("NT51950", "-cascade", "0.4.0", 2, 0x100000, 0x84016)]
    [InlineData("NT51951", "", "0.7.0", 0, 0x100000, 0x84016)]
    public void DpSectionsPartitionTheTpComplementAndOwnCmi(
        string ic, string suffix, string version, int count, int capacity, int bCmiStart)
    {
        using var workspace = TempWorkspace.Create("nfc-ab-dp-declarations");
        TrustedProfileBundleCatalog catalog = AbMergeCandidateTestSupport.LoadSourceCandidateCatalog(
            workspace, "nt51950-ab-merge", BundleHash);
        ArgumentNullException.ThrowIfNull(ic);
        if (suffix == "-desay")
        {
            V2CompositionPlanCompileResult rejected = catalog.Compile(
                $"{ic.ToLowerInvariant()}-ab-merge{suffix}", version, ic, ExperienceIds.AbMerge, capacity,
                count == 0 ? null : new TopologySelection(count, $"{count} IC", TopologySelectionSource.Requested, "test"), []);
            Assert.False(rejected.IsCompiled);
            Assert.Equal("profile.v2.selection.not-found", Assert.Single(rejected.Issues).Code);
            return;
        }

        FirmwareImageMap map = Compile(catalog, ic, suffix, version, count, capacity, false)
            .V2Details.Provenance.ResolvedMap.ImageMap;
        FirmwareRegion bCmi = Assert.Single(map.Regions, region => region.RegionId == "b-cmi-dp-version");
        Assert.Equal("flash", map.AddressSpaceId);
        Assert.Equal(new ByteRange(bCmiStart, 3), bCmi.Range);
        if (suffix == "-desay")
        {
            FirmwareRegion tail = Assert.Single(map.Regions,
                region => region.RegionId == "dp-container-tail");
            Assert.Equal(FirmwareRegionOwner.Dp, tail.Owner);
            Assert.Equal(FirmwareRegionKind.Image, tail.Kind);
        }
        Assert.DoesNotContain(map.Regions, region => region.Owner == FirmwareRegionOwner.Unknown ||
            region.Kind == FirmwareRegionKind.Unmapped);
        FirmwareRegion[] sections = [.. map.Regions.Where(region =>
            region.Owner == FirmwareRegionOwner.Tp ||
            (region.Owner == FirmwareRegionOwner.Dp && region.Kind == FirmwareRegionKind.Image))
            .OrderBy(region => region.Range.Start)];
        long cursor = 0;
        foreach (FirmwareRegion section in sections)
        {
            Assert.Equal(cursor, section.Range.Start);
            cursor = section.Range.EndExclusive;
        }
        Assert.Equal(capacity, cursor);
        Assert.Contains("owner-decision-2026-09-29-nt51950-dp-ranges", map.EvidenceRefs);
        foreach (FirmwareRegion region in map.Regions.Where(region => region.Owner == FirmwareRegionOwner.Dp))
        {
            Assert.Equal(1, region.Alignment);
            FirmwareRegion[] children = [.. map.Regions.Where(child => child.ParentRegionId == region.RegionId)];
            bool isCmi = region.RegionId.EndsWith("-cmi-dp-version", StringComparison.Ordinal);
            Assert.Equal(isCmi || children.Length > 0 ? FirmwareWriteConstraint.ExplicitRange :
                FirmwareWriteConstraint.Forbidden, region.WriteConstraint);
            if (children.Length > 0)
            {
                long childCursor = region.Range.Start;
                foreach (FirmwareRegion child in children.OrderBy(child => child.Range.Start))
                {
                    Assert.Equal(childCursor, child.Range.Start);
                    childCursor = child.Range.EndExclusive;
                }
                Assert.Equal(region.Range.EndExclusive, childCursor);
            }
            if (isCmi)
            {
                FirmwareRegion parent = Assert.Single(map.Regions, candidate => candidate.RegionId == region.ParentRegionId);
                Assert.Equal(FirmwareRegionOwner.Dp, parent.Owner);
                Assert.Equal(FirmwareRegionKind.Image, parent.Kind);
                Assert.True(parent.Range.Contains(region.Range));
                Assert.Equal(FirmwareRegionKind.Command, region.Kind);
            }
        }
    }

    private static CompiledComposition Compile(TrustedProfileBundleCatalog catalog,
        string ic, string suffix, string version, int count, int capacity, bool dummy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ic);
        V2CompositionPlanCompileResult result = catalog.Compile(
            $"{ic.ToLowerInvariant()}-ab-merge{suffix}", version, ic, ExperienceIds.AbMerge, capacity,
            count == 0 ? null : new TopologySelection(count, $"{count} IC", TopologySelectionSource.Requested, "test"),
            [], selectedInputSlotIds: dummy ? [] : ["dp-ab-input"]);
        Assert.True(result.IsCompiled, string.Join(" | ", result.Issues.Select(issue => issue.Message)));
        return Assert.IsType<CompiledComposition>(result.CompiledComposition);
    }
}
