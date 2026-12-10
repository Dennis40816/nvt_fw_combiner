// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares every published route as values while keeping missing declarations visibly blocking.</summary>
public sealed partial class IcCatalogCompatibilityTests(IcCatalogBaselineFixture fixture) : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>All 90 published routes and all 11 ICs retain their V2 values, an exact retirement pin, or a blocking pin.</summary>
    [Fact]
    public void AllRoutesAndIcsHaveFullValueComparisonsAndBlockingPins()
    {
        IcCatalogProjection projection = Project();
        IcCatalogPolicyProjectionResult joined = IcCatalogPolicyProjection.Join(projection);

        IcCatalogCompatibilityReport report = IcCatalogCompatibilityComparison.Compare(fixture.Baseline, projection, joined);

        // The V2 baseline keeps the four retired Standard capacity routes; "/routes" pins their exact removal.
        Assert.Equal(94, fixture.Baseline.Routes.Length);
        Assert.Contains(report.Facts, static fact => fact.Path == "/routes" &&
            fact.Disposition == IcCatalogComparisonDisposition.ApprovedDifference);
        Assert.Equal(90, projection.Routes.Length);
        Assert.True(joined.Succeeded);
        Assert.Equal(90, joined.Routes.Length);
        Assert.Empty(joined.Issues);
        IcCatalogCompatibilityComparison.AssertIssues(IcCatalogCompatibilityComparison.BaselineIssues,
            report.Pins.Select(static pin => pin.IcValue).OfType<IcCatalogIssue>());
        Assert.Equal(110, projection.Routes.Sum(static route => route.Selections.Length));
        Assert.Equal(["NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927", "NT51928", "NT51929", "NT51932", "NT51950", "NT51951"],
            fixture.Baseline.Ics.Select(static ic => ic.IcId));
        Assert.Equal(fixture.Baseline.Ics.Select(static ic => ic.IcId),
            projection.Documents.SelectMany(static document => document.IcIds).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(report.Facts, static fact => fact.Disposition == IcCatalogComparisonDisposition.Different);
        Assert.NotEmpty(report.Pins);
        Assert.All(report.Pins, pin => Assert.Contains(report.Facts, fact => fact.Path == pin.Path &&
            fact.Disposition == IcCatalogComparisonDisposition.MissingDeclaration &&
            IcCatalogCompatibilityComparison.SameValue(pin.ProductValue, fact.ProductValue) &&
            IcCatalogCompatibilityComparison.SameValue(pin.IcValue, fact.IcValue)));
        Assert.False(report.CanSwitch);
    }

    /// <summary>The compatibility baseline retains policy identity and exact decisions instead of deriving support.</summary>
    [Fact]
    public void BaselineRetainsEveryPolicyValueAndKnownSelectorDefaults()
    {
        Assert.Equal("canonical-capability-policy", fixture.Baseline.CatalogId);
        Assert.Equal("1.25.0", fixture.Baseline.CatalogVersion);
        Assert.Equal("dbd8a1b8f19b56f1dad4aa472b412bbe1bff4b2f5d0a6494e8f8bef9da3c739d", fixture.Baseline.SourceSha256);
        Assert.Equal("NT51950", fixture.Baseline.Defaults.PreferredIc);
        Assert.Equal("NT51926", fixture.Baseline.Defaults.FallbackIc);
        CanonicalCapabilityPolicySnapshot baselinePolicy = CanonicalCapabilityCatalogMigrationTests.RebindV2Policy(
            CanonicalCapabilityCatalogMigrationTests.LoadV2Policy(), new V2BuiltInFirmwareSource());
        Assert.All(fixture.Baseline.Routes, route =>
        {
            CanonicalCapabilityPolicyRoute row = Assert.Single(baselinePolicy.Routes,
                policy => policy.Identity.RouteId == route.Identity.RouteId);
            Assert.Equivalent(row.Identity, route.Identity, strict: true);
            Assert.Equivalent(row.Authoring, route.Support.Authoring, strict: true);
            Assert.Equivalent(row.Publication, route.Support.Publication, strict: true);
            Assert.Equivalent(row.Evidence, route.Support.Evidence, strict: true);
            Assert.NotEmpty(route.Profiles);
            Assert.NotEmpty(route.ReportIdentities);
        });
    }

    /// <summary>General capacity defaults are pinned independently of YAML enumeration or a representative layout.</summary>
    [Theory]
    [InlineData("NT51917", 0x40000L)]
    [InlineData("NT51919", 0x40000L)]
    [InlineData("NT51923", 0x40000L)]
    [InlineData("NT51926", 0x40000L)]
    [InlineData("NT51927", 0x40000L)]
    [InlineData("NT51928", 0x80000L)]
    [InlineData("NT51929", 0x40000L)]
    [InlineData("NT51932", 0x40000L)]
    [InlineData("NT51950", 0x100000L)]
    [InlineData("NT51951", 0x100000L)]
    public void GeneralInitialCapacityRetainsProductValue(string icId, long capacity)
    {
        IcCatalogGeneralInitialValue initial = Assert.Single(fixture.Baseline.Ics, ic => ic.IcId == icId).GeneralInitialValue;

        Assert.Null(initial.Rejection);
        Assert.Equal(new GeneralMergeOutputInitializer(capacity, 0), initial.Initializer);
    }

    /// <summary>A currently refused default is retained as a refusal instead of an invented capacity.</summary>
    [Fact]
    public void GeneralInitialCapacityRetainsNt51925Refusal()
    {
        IcCatalogGeneralInitialValue initial = Assert.Single(fixture.Baseline.Ics, static ic => ic.IcId == "NT51925").GeneralInitialValue;

        Assert.Null(initial.Initializer);
        Assert.NotNull(initial.Rejection);
        Assert.NotEmpty(initial.Rejection);
    }

    /// <summary>Family identity and sharing kinds remain explicit per IC, including standalone members.</summary>
    [Theory]
    [InlineData("NT51917", "nt51917-nt51927-nt51928-canonical-container", CapabilityFamilyRelationship.PerfectAlias)]
    [InlineData("NT51919", "nt51929-nt51932", CapabilityFamilyRelationship.PerfectAlias)]
    [InlineData("NT51923", null, CapabilityFamilyRelationship.Standalone)]
    [InlineData("NT51925", null, CapabilityFamilyRelationship.Standalone)]
    [InlineData("NT51926", null, CapabilityFamilyRelationship.Standalone)]
    [InlineData("NT51927", "nt51917-nt51927-nt51928-canonical-container", CapabilityFamilyRelationship.PerfectAlias)]
    [InlineData("NT51928", "nt51917-nt51927-nt51928-canonical-container", CapabilityFamilyRelationship.PartialAlias)]
    [InlineData("NT51929", "nt51929-nt51932", CapabilityFamilyRelationship.PerfectAlias)]
    [InlineData("NT51932", "nt51929-nt51932", CapabilityFamilyRelationship.PerfectAlias)]
    [InlineData("NT51950", "nt51950-nt51951-dp-perspective", CapabilityFamilyRelationship.PartialAlias)]
    [InlineData("NT51951", "nt51950-nt51951-dp-perspective", CapabilityFamilyRelationship.PartialAlias)]
    public void FamilyDisclosureRetainsCurrentIdentityAndKind(string icId, string? familyId, CapabilityFamilyRelationship relationship)
    {
        CapabilityFamilySummary summary = Assert.Single(fixture.Baseline.Ics, ic => ic.IcId == icId).Family;

        Assert.Equal(familyId, summary.FamilyId);
        Assert.Equal(relationship, summary.Relationship);
    }

    /// <summary>Absence of current technical-capability declarations is captured explicitly, not promoted to support.</summary>
    [Fact]
    public void EmptyCapabilityBindingsRemainAnExplicitBaselineValue()
    {
        Assert.NotEmpty(fixture.Baseline.Families);
        Assert.All(fixture.Baseline.Families, static family => Assert.Empty(family.CapabilityBindings));
    }

    /// <summary>Projection retains full selected declarations, including every layout, rule, option, input and document identity.</summary>
    [Fact]
    public void EverySelectedDeclarationIsProjectedAsFullValues()
    {
        IcCatalogProjection projection = Project();

        Assert.All(projection.Routes, route => Assert.All(route.Selections, selection =>
        {
            IcCatalogSelectionDeclaration declaration = fixture.Publications.First(publication => publication.Axes == route.Axes)
                .Selections.First(item => IcRuleRouteComparisonFixture.MatchesSelection(item,
                    selection.Identity.BindingId, selection.Identity.LayoutId, selection.Identity.PlanId, selection.SelectionFacts));
            IcRuleSelection expected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                fixture.Catalog, route.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
            Assert.Equivalent(expected.Layout, selection.Layout, strict: true);
            Assert.Equivalent(expected.Binding, selection.Binding, strict: true);
            Assert.Equal(fixture.Catalog.Rules[expected.Binding.RuleId].IcRefs, selection.RuleIcRefs);
            Assert.Equivalent(expected.Plan, selection.Plan, strict: true);
            Assert.Equivalent(expected.Naming, selection.Naming, strict: true);
            // The one selection that shares a plan with an LDC selection while it forbids the LDC input.
            IEnumerable<string> listed = selection.Identity.BindingId == "nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay"
                ? expected.Plan.UsesInputs.Where(static id => id != "ldc-input")
                : expected.Plan.UsesInputs;
            Assert.Equal(listed, selection.Inputs.Select(static input => input.Id));
            Assert.Equal(expected.Ic.SourcePath, selection.Identity.Document.SourcePath);
            Assert.Equal(expected.Ic.IcIds.Order(StringComparer.Ordinal), selection.Identity.Document.IcIds);
            Assert.Equal(expected.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal),
                selection.SelectionFacts.OrderBy(static pair => pair.Key, StringComparer.Ordinal));
            Assert.All(selection.Options, option =>
            {
                IcSetting expectedOption = (option.Scope == IcCatalogOptionScope.Setting ? expected.Plan.Settings : expected.Plan.OptionDefaults)
                    .First(setting => setting.Id == option.Id);
                Assert.Equal(expectedOption.Default, option.Default);
                Assert.Equal(expectedOption.Type, option.Type);
                Assert.Equal(expectedOption.Values, option.Values);
                Assert.Equal(expectedOption.MinimumLength, option.MinimumLength);
                Assert.Equal(expectedOption.MaximumLength, option.MaximumLength);
            });
            Assert.Equal(expected.Plan.Settings.Length + expected.Plan.OptionDefaults.Length, selection.Options.Length);
        }));
    }

    private IcCatalogProjection Project()
    {
        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, fixture.Publications);
        Assert.True(result.Succeeded, string.Join(", ", result.Issues));
        return Assert.IsType<IcCatalogProjection>(result.Projection);
    }
}
