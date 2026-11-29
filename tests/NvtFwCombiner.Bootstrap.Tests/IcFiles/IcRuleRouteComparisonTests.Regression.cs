// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins route dispositions and guards the repaired comparison-fixture selections.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Requires the complete non-PASS route set and the declared reason for each failure.</summary>
    [Fact]
    public void NonPassRoutesAndReasonsRemainExplicitlyPinned()
    {
        Dictionary<string, (string Status, string Reason)> expected = ExpectedNonPassRows()
            .Select(static row => row.Split('|', 3)).ToDictionary(static parts => parts[0],
                static parts => (parts[1], parts[2]), StringComparer.Ordinal);
        Dictionary<string, IcRuleRouteComparisonResult[]> actual = NonPassSnapshot();

        AssertNonPassSnapshot(expected, actual);
    }

    /// <summary>Proves the snapshot assertion rejects a new fallback and a changed known reason.</summary>
    [Theory]
    [InlineData("unexpected-route", "known reason")]
    [InlineData("known-route", "different reason")]
    public void NonPassSnapshotRejectsUnlistedFallbackOrChangedReason(string routeId, string reason)
    {
        Dictionary<string, (string Status, string Reason)> expected = new(StringComparer.Ordinal)
        {
            ["known-route"] = ("BLOCKED", "known reason"),
        };
        Dictionary<string, IcRuleRouteComparisonResult[]> actual = new(StringComparer.Ordinal)
        {
            [routeId] = [new IcRuleRouteComparisonResult("BLOCKED", false, reason)],
        };

        _ = Assert.ThrowsAny<XunitException>(() => AssertNonPassSnapshot(expected, actual));
    }

    /// <summary>Uses the same Common FW version or LDC selection for both actual compiler paths.</summary>
    [Theory]
    [InlineData("NT51925", "nt51925-standard-merge-256k", false)]
    [InlineData("NT51925", "nt51925-standard-merge-fw2-256k", false)]
    [InlineData("NT51928", "nt51928-standard-merge-256k", false)]
    [InlineData("NT51928", "nt51928-standard-merge-512k", true)]
    public void GroupedStandardRouteUsesItsExactTypedSelection(string icId, string layoutId, bool ldc)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection(icId, layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, selection.Binding, selection.Facts)).Value;
        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);

        CompiledComposition existing = CompileSelectedStandard(identity, rule);
        IcRuleRouteComparisonResult comparison = CompareSelection(catalog, identity, route, selection);

        Assert.Equal(layoutId, existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
        Assert.Equal(ldc, existing.Plan.AddressSpaces.Any(static space => space.AddressSpaceId == "ldc-input"));
        Assert.True(comparison.Compared, comparison.Detail);
    }

    /// <summary>Reports the actual fixed-source overlap blocker instead of requiring nonexistent explicit mappings.</summary>
    [Theory]
    [InlineData("nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    [InlineData("nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    public void FixedCascadeDeclarationReachesItsActualCompilerComparison(string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();

        IcRuleRouteComparisonResult comparison = CompareSelection(catalog, RouteIdentity(route.RouteId), route, selection);

        Assert.False(comparison.Compared, comparison.Detail);
        Assert.Equal("BLOCKED", comparison.Status);
        Assert.True(comparison.Detail.StartsWith("fixed-source staging contract:", StringComparison.Ordinal), comparison.Detail);
        Assert.Contains("IC-rule compile: InvalidCompilation", comparison.Detail, StringComparison.Ordinal);
        Assert.Contains("overlaps earlier operation", comparison.Detail, StringComparison.Ordinal);
    }

    /// <summary>Runs a concrete mapping through every canonical logical-output General Merge route.</summary>
    [Theory]
    [InlineData("NT51917")]
    [InlineData("NT51919")]
    [InlineData("NT51923")]
    [InlineData("NT51926")]
    [InlineData("NT51927")]
    [InlineData("NT51928")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void GeneralMergeRouteComparesConcreteMapping(string icId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection(icId, "logical-output");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();

        IcRuleRouteComparisonResult comparison = CompareSelection(catalog, RouteIdentity(route.RouteId), route, selection);

        Assert.True(comparison.Status == "PASS", comparison.Detail);
        Assert.True(comparison.Compared, comparison.Detail);
    }

    /// <summary>Reports the imported General Replace DP authorization gap without changing imported facts.</summary>
    [Fact]
    public void GeneralReplaceReportsDeclaredDpMappingGap()
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) =
            InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();

        IcRuleRouteComparisonResult comparison = CompareSelection(catalog, RouteIdentity(route.RouteId), route, selection);

        Assert.Equal("BLOCKED", comparison.Status);
        Assert.Contains("IC-rule compile: InvalidField", comparison.Detail, StringComparison.Ordinal);
        Assert.Contains("route-comparison-general", comparison.Detail, StringComparison.Ordinal);
    }

    /// <summary>Both General Merge paths reject ReplaceRange rather than silently lowering a different operation.</summary>
    [Fact]
    public void GeneralMergeCompilersRejectReplaceMapping()
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection("NT51926", "logical-output");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, selection.Binding, selection.Facts)).Value;
        GeneralMergeV2CandidateRegistration registration = BuiltInV2RegistrationRegistry.GeneralMergeByIc[route.IcId];
        ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(0, 2));

        V2CompositionPlanCompileResult old = registration.Bundle.CompileLogicalOutput(registration.ProfileId,
            registration.ProfileVersion, route.IcId, new V2LogicalOutputCompileRequest(new GeneralMergeOutputInitializer(4),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping]));
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 2)], [mapping], []));

        Assert.Null(old.CompiledComposition);
        Assert.Contains(old.Issues, static issue => issue.Code == "profile.v2.logical.mapping-invalid");
        Assert.Equal("profile.v2.logical.mapping-invalid",
            Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error.Subject);
    }

    /// <summary>Both General Replace paths retain the refusal to write TP without an approved refresh stage.</summary>
    [Fact]
    public void GeneralReplaceCompilersRejectTpMappingWithoutRefresh()
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) =
            InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, selection.Binding, selection.Facts)).Value;
        GeneralReplaceV2Registration registration = BuiltInV2RegistrationRegistry.GeneralReplaceByIc[route.IcId];
        ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange,
            new ByteRange(rule.Layout.Regions["normal-ctrlram"].Range.Start, 2));

        V2CompositionPlanCompileResult old = registration.Compile(0x40000,
            [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]);
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
            new IcRuleCompileRequest([new IcResolvedInput("reference", "reference-base", 0x40000),
                new IcResolvedInput("source-1", "source", 2)], [mapping], []));

        Assert.Null(old.CompiledComposition);
        Assert.Equal("profile.v2.runtime-reference-replace.processor-required",
            Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error.Subject);
    }

    private static (IcRuleInventoryRoute Route, IcRuleInventorySelection Selection) InventorySelection(string icId, string layoutId)
    {
        return IcRuleRouteComparisonFixture.LoadRoutes().Where(route => route.IcId == icId)
            .SelectMany(static route => route.Selections.Select(selection => (Route: route, Selection: selection)))
            .First(item => item.Selection.Layout == layoutId);
    }

    private static CapabilityRouteIdentity RouteIdentity(string routeId)
    {
        return NvtFwCombiner.Infrastructure.Capabilities.BuiltInCanonicalCapabilityPolicy.Load().Routes
            .First(route => route.Identity.RouteId == routeId).Identity;
    }

    private static Dictionary<string, IcRuleRouteComparisonResult[]> NonPassSnapshot()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        Dictionary<string, CapabilityRouteIdentity> identities =
            NvtFwCombiner.Infrastructure.Capabilities.BuiltInCanonicalCapabilityPolicy.Load().Routes
                .ToDictionary(static route => route.Identity.RouteId, static route => route.Identity, StringComparer.Ordinal);
        return IcRuleRouteComparisonFixture.LoadRoutes().ToDictionary(static route => route.RouteId,
                route => CompareRouteNonPass(catalog, identities[route.RouteId], route), StringComparer.Ordinal)
            .Where(static pair => pair.Value.Length != 0).ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
    }

    private static IcRuleRouteComparisonResult[] CompareRouteNonPass(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleInventoryRoute route)
    {
        return [.. route.Selections.Select(selection => CompareSelection(catalog, identity, route, selection))
            .DefaultIfEmpty(new IcRuleRouteComparisonResult("BLOCKED", false, "no owner-inventory selections"))
            .Where(static result => result.Status != "PASS")];
    }

    private static void AssertNonPassSnapshot(Dictionary<string, (string Status, string Reason)> expected,
        Dictionary<string, IcRuleRouteComparisonResult[]> actual)
    {
        string[] changed = [.. expected.Keys.Except(actual.Keys).Select(static key => $"now PASS: {key}"),
            .. actual.Keys.Except(expected.Keys).Select(key => $"new non-PASS: {key} {actual[key][0].Detail}")];
        Assert.True(changed.Length == 0, string.Join(Environment.NewLine, changed));
        Assert.All(actual, pair => Assert.All(pair.Value, result =>
        {
            Assert.Equal(expected[pair.Key].Status, result.Status);
            Assert.Contains(expected[pair.Key].Reason, result.Detail, StringComparison.Ordinal);
        }));
    }

    private static string[] ExpectedNonPassRows()
    {
        // Pinned by source inspection against the owner's 50 PASS / 6 DIFF /
        // 38 BLOCKED baseline. This is an assertion, not a host execution claim.
        return
        [
            "route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k|BLOCKED|compiler family is outside the current typed IC-rule compiler.",
            "route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k|BLOCKED|compiler family is outside the current typed IC-rule compiler.",
            "route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k|BLOCKED|compiler family is outside the current typed IC-rule compiler.",
            "route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|BLOCKED|compiler family is outside the current typed IC-rule compiler.",
            "route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|BLOCKED|compiler family is outside the current typed IC-rule compiler.",
            "route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|BLOCKED|compiler family is outside the current typed IC-rule compiler.",
            "route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k|BLOCKED|bank processing and address rebases are outside the current typed IC-rule compiler",
            "route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work|BLOCKED|placed-write is not supported by the current typed IC-rule compiler",
            "route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k|BLOCKED|IC-rule compile: InvalidField",
            "route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k|BLOCKED|fixed-source staging contract: IC-rule compile: InvalidCompilation",
            "route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k|BLOCKED|fixed-source staging contract: IC-rule compile: InvalidCompilation",
            "route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k|DIFF|addressSpaces[0].allowedInputLengths.count: expected=1, actual=0",
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k|DIFF|addressSpaces[0].allowedInputLengths.count: expected=1, actual=0",
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k|DIFF|addressSpaces[0].allowedInputLengths.count: expected=1, actual=0",
            "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|DIFF|addressSpaces[0].allowedInputLengths.count: expected=1, actual=0",
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k|DIFF|addressSpaces[0].allowedInputLengths.count: expected=1, actual=0",
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|DIFF|addressSpaces[0].allowedInputLengths.count: expected=1, actual=0",
        ];
    }
}
