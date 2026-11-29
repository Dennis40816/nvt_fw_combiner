using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Protected-child regressions at the runtime mapping compiler and shared access contract.</summary>
public sealed partial class TrustedProfileBundleCatalogReplaceLoweringTests
{
    /// <summary>General Replace cannot hide a protected child inside an otherwise writable target.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(0, 16)]
    [InlineData(1, 1)]
    [InlineData(0, 3)]
    public void GeneralReplaceRejectsTargetsOverlappingForbiddenChildren(int start, int length)
    {
        V2CompositionPlanCompileResult result = CompileProtectedChildReplace(start, length);

        Assert.False(result.IsCompiled);
        Assert.Null(result.CompiledComposition);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal("profile.v2.plan.region-access-denied", issue.Code);
        Assert.Contains("physical write constraint 'Forbidden' for region 'protected'", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>Half-open target boundaries do not overlap the protected child.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 14)]
    public void GeneralReplaceAllowsTargetsAdjacentToForbiddenChildren(int start, int length)
    {
        V2CompositionPlanCompileResult result = CompileProtectedChildReplace(start, length);

        Assert.True(result.IsCompiled, string.Join(Environment.NewLine, result.Issues.Select(static issue => issue.Message)));
        Assert.Empty(result.Issues);
        CompiledComposition composition = Assert.IsType<CompiledComposition>(result.CompiledComposition);
        Assert.Equal(CompositionKind.Replace, composition.V2Details.CompositionKind);
        Assert.Equal(ImageInitializationKind.Reference, composition.Plan.OutputInitialization.Kind);
        Assert.Equal(new ByteRange(start, length), Assert.Single(composition.Plan.OrderedOperations).TargetRange);
    }

    /// <summary>The shared contract returns the target extent and exact protecting child for every overlap shape.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(0, 16)]
    [InlineData(1, 1)]
    [InlineData(0, 3)]
    public void TargetRestrictionRetainsForbiddenChildReason(int start, int length)
    {
        (FirmwareImageMap map, CompiledRegionAccessContract contract) = ProtectedChildContract();
        Dictionary<string, FirmwareRegion> regions = map.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        ByteRange target = new(start, length);

        CompiledReadOnlyRange restriction = Assert.IsType<CompiledReadOnlyRange>(
            contract.GetTargetWriteRestriction(target, "output", regions));

        Assert.Equal(new FirmwareAddressedRange("output", target), restriction.Range);
        Assert.Equal(CompiledReadOnlyReasonKind.PhysicalWriteConstraint, restriction.ReasonKind);
        Assert.Same(regions["protected"], restriction.GoverningRegion);
        Assert.Null(restriction.AccessRule);
    }

    /// <summary>A writable parent cannot erase the child's read-only bytes from the memory projection.</summary>
    [Fact]
    public void ReadOnlyProjectionRetainsForbiddenChildUnderWritableParent()
    {
        (FirmwareImageMap map, CompiledRegionAccessContract contract) = ProtectedChildContract();

        CompiledReadOnlyRange restriction = Assert.Single(contract.GetReadOnlyRanges(map));

        Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(1, 1)), restriction.Range);
        Assert.Equal(CompiledReadOnlyReasonKind.PhysicalWriteConstraint, restriction.ReasonKind);
        Assert.Equal("protected", restriction.GoverningRegion.RegionId);
    }

    /// <summary>Profile-only protection also applies when an explicit mapping spans its child.</summary>
    [Theory]
    [InlineData("hidden")]
    [InlineData("read-only")]
    public void GeneralReplaceRejectsTargetsAcrossProfileProtectedChildren(string childAccess)
    {
        V2CompositionPlanCompileResult result = CompileProtectedChildReplace(0, 2, childAccess);

        Assert.False(result.IsCompiled);
        Assert.Null(result.CompiledComposition);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal("profile.v2.plan.region-access-denied", issue.Code);
        Assert.Contains("for region 'protected'", issue.Message, StringComparison.Ordinal);
        Assert.Contains("profile access", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>New overlap checks must not replace an existing parent-rule denial.</summary>
    [Theory]
    [InlineData(RegionAccessKind.Whole)]
    [InlineData(RegionAccessKind.ReadOnly)]
    [InlineData(RegionAccessKind.Hidden)]
    public void ExistingParentRuleDenialKeepsItsPrecedence(RegionAccessKind rootAccess)
    {
        (FirmwareImageMap map, CompiledRegionAccessContract contract) = ProtectedChildContract(rootAccess);
        Dictionary<string, FirmwareRegion> regions = map.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);

        CompiledReadOnlyRange restriction = Assert.IsType<CompiledReadOnlyRange>(
            contract.GetTargetWriteRestriction(new ByteRange(0, 2), "output", regions));

        Assert.Equal(CompiledReadOnlyReasonKind.ProfileAccess, restriction.ReasonKind);
        Assert.Same(regions["root"], restriction.GoverningRegion);
        Assert.Same(Assert.Single(contract.Requirements), restriction.AccessRule);
    }

    /// <summary>Missing permission remains the first refusal even when the target spans a forbidden child.</summary>
    [Fact]
    public void MissingAccessRuleDenialKeepsItsPrecedence()
    {
        (FirmwareImageMap map, _) = ProtectedChildContract();
        Dictionary<string, FirmwareRegion> regions = map.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        CompiledRegionAccessContract contract = new([], []);

        CompiledReadOnlyRange restriction = Assert.IsType<CompiledReadOnlyRange>(
            contract.GetTargetWriteRestriction(new ByteRange(0, 2), "output", regions));

        Assert.Equal(CompiledReadOnlyReasonKind.NoAccessRule, restriction.ReasonKind);
        Assert.Same(regions["root"], restriction.GoverningRegion);
        Assert.Null(restriction.AccessRule);
    }

    private static V2CompositionPlanCompileResult CompileProtectedChildReplace(int start, int length, string? childAccess = null)
    {
        JsonObject family = Assert.IsType<JsonObject>(JsonNode.Parse(
            RuntimeReferenceReplaceTestDocuments.FamilyJson(
                [new RuntimeReferenceReplaceMapDocument("map", 16)], "explicit-range")));
        JsonArray regions = Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(
            Assert.IsType<JsonArray>(family["regionSets"])[0])["regions"]);
        regions.Add(ProtectedChildRegion("left", 0, 1, "explicit-range"));
        regions.Add(ProtectedChildRegion("protected", 1, 1, childAccess is null ? "forbidden" : "explicit-range"));
        regions.Add(ProtectedChildRegion("right", 2, 14, "explicit-range"));
        string familyJson = family.ToJsonString();
        JsonObject profile = Assert.IsType<JsonObject>(JsonNode.Parse(
            RuntimeReferenceReplaceTestDocuments.ProfileJson(Hash(familyJson), "compilable", ["map"])));
        if (childAccess is not null)
        {
            Assert.IsType<JsonArray>(profile["regionAccessRules"]).Add(new JsonObject
            {
                ["regionId"] = "protected",
                ["access"] = childAccess,
                ["reason"] = "Synthetic protected child",
            });
        }
        TrustedProfileBundleCatalog catalog = CreateCatalog(familyJson, profile.ToJsonString());
        V2RuntimeReferenceReplaceCompileRequest request = RuntimeReferenceReplaceRequest(16, length,
            RuntimeReferenceReplaceMapping("protected-child-mapping", 10, new ByteRange(0, length), new ByteRange(start, length)));
        return catalog.CompileRuntimeReferenceReplace("runtime-general-replace", "1.0.0", LogicalTestMemberId, request);
    }

    private static JsonObject ProtectedChildRegion(string id, int start, int length, string constraint)
    {
        return new JsonObject
        {
            ["regionId"] = id,
            ["parentRegionId"] = "root",
            ["owner"] = "dp",
            ["kind"] = "code",
            ["range"] = new JsonObject { ["start"] = start, ["length"] = length },
            ["writeConstraint"] = constraint,
            ["alignment"] = 1,
        };
    }

    private static (FirmwareImageMap Map, CompiledRegionAccessContract Contract) ProtectedChildContract(
        RegionAccessKind rootAccess = RegionAccessKind.ExplicitRange)
    {
        FirmwareRegion root = new("root", null, FirmwareRegionOwner.Dp, FirmwareRegionKind.Image,
            new ByteRange(0, 16), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion[] regions =
        [
            root,
            new("left", "root", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
                new ByteRange(0, 1), FirmwareWriteConstraint.ExplicitRange),
            new("protected", "root", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
                new ByteRange(1, 1), FirmwareWriteConstraint.Forbidden),
            new("right", "root", FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
                new ByteRange(2, 14), FirmwareWriteConstraint.ExplicitRange),
        ];
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("protected-map", "flash",
            new FirmwareMapApplicability(["NT00001"], [ExperienceIds.GeneralReplace],
                TopologyRequirement.NoTopologyConstraint(), 16),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("physical", "flash", regions, ["synthetic-protection"])], [], ["synthetic-protection"]);
        CompiledRegionAccessContract contract = new(
            [new CompiledRegionAccessRequirement("root", rootAccess, "Synthetic parent access", [], [root])], []);
        return (map, contract);
    }
}
