// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises closed publication, source selection and exact support joins.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Existing layouts, rules and bindings never constitute publication by themselves.</summary>
    [Fact]
    public void NoPublicationMeansNoRoutesAndEveryPolicyRowIsAnOrphan()
    {
        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, []);
        IcCatalogProjection projection = Assert.IsType<IcCatalogProjection>(result.Projection);

        IcCatalogPolicyProjectionResult joined = IcCatalogPolicyProjection.Join(projection, fixture.Policy);

        Assert.True(result.Succeeded);
        Assert.Empty(projection.Routes);
        Assert.False(joined.Succeeded);
        Assert.Empty(joined.Routes);
        IcCatalogCompatibilityComparison.AssertIssues(fixture.Policy.Routes.Select(static row =>
            new IcCatalogIssue(IcCatalogIssueCode.PolicyRouteMissing, new IcCatalogRouteAxes(row.Identity.IcId,
                row.Identity.WorkflowId, row.Identity.IcCountVariant, row.Identity.MapVariant))), joined.Issues);
    }

    /// <summary>Adding unlisted source declarations cannot alter the published projection.</summary>
    [Fact]
    public void AdditionalLayoutRuleAndBindingRemainUnpublished()
    {
        IcCatalogProjection expected = Project();
        IcFacts source = fixture.Catalog.Ics.Values.First();
        IcLayout layout = source.Layouts.Values.First() with { Id = "unpublished-layout" };
        IcRuleBinding binding = source.Bindings.Values.First() with { Id = "unpublished-binding" };
        IcRule rule = fixture.Catalog.Rules.Values.First() with { Id = "unpublished-rule" };
        IcRuleCatalog changed = fixture.Catalog with
        {
            Ics = fixture.Catalog.Ics.SetItem(source.SourcePath, source with
            {
                Layouts = source.Layouts.Add(layout.Id, layout),
                Bindings = source.Bindings.Add(binding.Id, binding),
            }),
            Rules = fixture.Catalog.Rules.Add(rule.Id, rule),
        };

        IcCatalogProjectionResult actual = IcCatalogProjector.Project(changed, fixture.Publications);

        Assert.True(actual.Succeeded);
        Assert.Equivalent(expected, actual.Projection, strict: true);
    }

    /// <summary>Publication order never chooses an option default or a route.</summary>
    [Fact]
    public void ReversingPublicationOrderPreservesAllProjectedValues()
    {
        IcCatalogProjection expected = Project();

        IcCatalogProjectionResult actual = IcCatalogProjector.Project(fixture.Catalog, fixture.Publications.Reverse());

        Assert.True(actual.Succeeded);
        Assert.Equivalent(expected, actual.Projection, strict: true);
        Assert.Equal(expected.Routes.Select(static route => route.Axes),
            actual.Projection!.Routes.Select(static route => route.Axes));
    }

    /// <summary>A missing explicit selection is an error instead of a first-layout fallback.</summary>
    [Fact]
    public void EmptySelectionFailsClosed()
    {
        IcCatalogRoutePublication publication = fixture.Publications[0] with { Selections = [] };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, [publication]);

        Assert.Null(result.Projection);
        Assert.Equal(IcCatalogIssueCode.MissingSelection, Assert.Single(result.Issues).Code);
    }

    /// <summary>Required settings without declared defaults cannot use source enumeration as a default.</summary>
    [Fact]
    public void MissingGeneralLengthDoesNotAcquireADefaultFromYamlOrder()
    {
        IcCatalogRoutePublication publication = fixture.Publications.First(static route => route.Axes.WorkflowId == ExperienceIds.GeneralMerge);
        IcCatalogSelectionDeclaration selection = publication.Selections[0];
        publication = publication with { Selections = [selection with { Facts = selection.Facts.Remove("setting.requested-output-length") }] };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, [publication]);

        Assert.Null(result.Projection);
        IcCatalogIssue issue = Assert.Single(result.Issues);
        Assert.Equal(IcCatalogIssueCode.SelectionRejected, issue.Code);
        Assert.Equal(IcFileErrorCode.MissingFact, issue.SourceError!.Code);
    }

    /// <summary>The declared source, layout and plan must all match the selected rule result.</summary>
    [Theory]
    [InlineData("source")]
    [InlineData("layout")]
    [InlineData("plan")]
    public void ChangedSelectionIdentityIsRejected(string property)
    {
        IcCatalogRoutePublication publication = fixture.Publications[0];
        IcCatalogSelectionDeclaration selection = publication.Selections[0];
        IcCatalogSelectionDeclaration changed = property switch
        {
            "source" => selection with { SourcePath = "ic/other.yaml" },
            "layout" => selection with { LayoutId = "other-layout" },
            "plan" => selection with { PlanId = "other-plan" },
            _ => throw new InvalidOperationException("Unknown mutation."),
        };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, [publication with { Selections = [changed] }]);

        Assert.Null(result.Projection);
        Assert.Equal(IcCatalogIssueCode.SelectionIdentityMismatch, Assert.Single(result.Issues).Code);
    }

    /// <summary>Rule kind is the workflow authority; publication cannot relabel a route.</summary>
    [Fact]
    public void WorkflowCannotDisagreeWithTheSelectedPlan()
    {
        IcCatalogRoutePublication publication = Assert.Single(fixture.Publications, static route =>
            route.Axes == new IcCatalogRouteAxes("NT51917", ExperienceIds.StandardMerge, "selector-free", "nt51927-standard-merge-256k"));
        IcCatalogRouteAxes axes = publication.Axes with { WorkflowId = ExperienceIds.GeneralMerge };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog,
            [publication with { Axes = axes }]);

        Assert.Null(result.Projection);
        // The only selected Standard layout rejects the relabeling.
        IcCatalogCompatibilityComparison.AssertIssues(
            [new IcCatalogIssue(IcCatalogIssueCode.WorkflowMismatch, axes, "ic/nt51917.yaml", ExperienceIds.StandardMerge)],
            result.Issues);
    }

    /// <summary>Policy and route joins are exact and closed in both directions.</summary>
    [Fact]
    public void UnlistedRouteAndOrphanPolicyAreTypedErrors()
    {
        IcCatalogProjection projection = Project();
        IcCatalogRouteFacts changed = projection.Routes[0] with { Axes = projection.Routes[0].Axes with { MapVariant = "unlisted-map" } };

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(
            projection with { Routes = projection.Routes.SetItem(0, changed) }, fixture.Policy);

        Assert.False(result.Succeeded);
        Assert.Empty(result.Routes);
        IcCatalogRouteAxes originalAxes = projection.Routes[0].Axes;
        Assert.Equal(new IcCatalogIssue(IcCatalogIssueCode.MissingPolicy, changed.Axes),
            Assert.Single(result.Issues, static issue => issue.Code == IcCatalogIssueCode.MissingPolicy));
        Assert.Equal(new IcCatalogIssue(IcCatalogIssueCode.PolicyRouteMissing, originalAxes),
            Assert.Single(result.Issues, static issue => issue.Code == IcCatalogIssueCode.PolicyRouteMissing));
        IcCatalogCompatibilityComparison.AssertIssues(
            [.. IcCatalogCompatibilityComparison.BaselineIssues.Where(issue => issue.Axes != originalAxes),
                new IcCatalogIssue(IcCatalogIssueCode.MissingPolicy, changed.Axes),
                new IcCatalogIssue(IcCatalogIssueCode.PolicyRouteMissing, originalAxes)], result.Issues);
    }

    /// <summary>Two IC ids in one source document never inherit one another's support or evidence.</summary>
    [Fact]
    public void SharedDocumentDoesNotGrantSupportToAnUnlistedSiblingIc()
    {
        IcCatalogProjection all = Project();
        IcCatalogRouteFacts first = Assert.Single(all.Routes, static route =>
            route.Axes == new IcCatalogRouteAxes("NT51929", ExperienceIds.GeneralMerge, "not-applicable", "generic"));
        IcCatalogRouteFacts sibling = Assert.Single(all.Routes, static route =>
            route.Axes == new IcCatalogRouteAxes("NT51919", ExperienceIds.GeneralMerge, "not-applicable", "generic"));
        Assert.Equal("ic/nt51929.yaml", first.Selections[0].Identity.Document.SourcePath);
        Assert.Equal(first.Selections[0].Identity.Document.SourcePath, sibling.Selections[0].Identity.Document.SourcePath);
        Assert.Equal(["NT51919", "NT51929", "NT51932"], first.Selections[0].Identity.Document.IcIds);
        Assert.Equal(first.Selections[0].Identity.Document.IcIds, sibling.Selections[0].Identity.Document.IcIds);
        IcCatalogProjection selected = all with { Routes = [first, sibling] };
        CanonicalCapabilityPolicyRoute row = Assert.Single(fixture.Policy.Routes, static candidate =>
            candidate.Identity.IcId == "NT51929" && candidate.Identity.WorkflowId == ExperienceIds.GeneralMerge);
        CanonicalCapabilityPolicySnapshot policy = fixture.Policy with { Routes = [row] };

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(selected, policy);

        Assert.False(result.Succeeded);
        Assert.Empty(result.Routes);
        IcCatalogCompatibilityComparison.AssertIssues(
            [new IcCatalogIssue(IcCatalogIssueCode.MissingPolicy, sibling.Axes)], result.Issues);
    }

    /// <summary>Unknown integrity remains unknown and cannot join a supported decision.</summary>
    [Fact]
    public void UnknownIntegrityCannotBecomeSupported()
    {
        IcCatalogProjection projection = Project();
        CanonicalCapabilityPolicyRoute policy = fixture.Policy.Routes.First(static row => row.Publication.Value == CapabilityPublicationStatus.Supported);
        IcCatalogRouteFacts route = projection.Routes.First(candidate => candidate.Axes.IcId == policy.Identity.IcId &&
            candidate.Axes.WorkflowId == policy.Identity.WorkflowId && candidate.Axes.IcCountVariant == policy.Identity.IcCountVariant &&
            candidate.Axes.MapVariant == policy.Identity.MapVariant);
        IcCatalogSelectedFacts selection = route.Selections[0];
        IcIntegrity unknown = new("unknown-test", null, "unknown", "No declared integrity contract.", [], []);
        route = route with
        {
            Selections = route.Selections.SetItem(0, selection with
            {
                Layout = selection.Layout with { Integrity = selection.Layout.Integrity.Add(unknown) },
            }),
        };

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(projection with { Routes = [route] }, fixture.Policy with { Routes = [policy] });

        Assert.Empty(result.Routes);
        IcCatalogCompatibilityComparison.AssertIssues(
            [new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity, route.Axes)], result.Issues);
    }

    /// <summary>Duplicate publications do not silently replace an earlier route.</summary>
    [Fact]
    public void DuplicatePublicationIsRejected()
    {
        IcCatalogRoutePublication publication = fixture.Publications[0];

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, [publication, publication]);

        Assert.Null(result.Projection);
        Assert.Equal(IcCatalogIssueCode.DuplicatePublication, Assert.Single(result.Issues).Code);
    }

    /// <summary>A declared default wins even when it is not the first choice and no fact supplies it.</summary>
    [Fact]
    public void BankDefaultComesFromTheSettingInsteadOfChoiceOrder()
    {
        IcCatalogRoutePublication publication = fixture.Publications.First(route => route.Selections[0].Facts.ContainsKey("setting.banks"));
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        declaration = declaration with { Facts = declaration.Facts.Remove("setting.banks") };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, [publication with { Selections = [declaration] }]);

        Assert.True(result.Succeeded, string.Join(", ", result.Issues));
        IcCatalogSelectedFacts selection = Assert.Single(Assert.Single(result.Projection!.Routes).Selections);
        IcSetting.Choice option = Assert.IsType<IcSetting.Choice>(Assert.Single(selection.Plan.Settings));
        Assert.Empty(selection.Plan.OptionDefaults);
        Assert.Equal("banks", option.Id);
        Assert.Equal(["a", "b", "both"], option.Values);
        Assert.Equal(IcFactValue.String("both"), option.Default);
        Assert.Equal(IcFactValue.String("both"), selection.SelectionFacts["setting.banks"]);
    }

    /// <summary>Composite bank overrides retain their stale-selection diagnostic for an unlisted choice.</summary>
    [Fact]
    public void BankChoiceRefusalDependsOnHowTheRouteAdmitsTheRequest()
    {
        const string key = "setting.banks";
        IcPublishedRoute compositeRoute = fixture.Catalog.PublishedRoutes.First(static row =>
            row.DynamicPublication is IcReferencePublication { Composite: not null });
        IcPublishedRoute route = compositeRoute with { RequestFacts = [] };
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        ImmutableDictionary<string, IcFactValue> valid = ImmutableDictionary<string, IcFactValue>.Empty.Add(key, declaration.Facts[key]);
        ImmutableDictionary<string, IcFactValue> invalid = valid.SetItem(key, IcFactValue.String("unknown"));

        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.SelectPublished(fixture.Catalog, route, declaration, valid)).Value;
        IcFileError implicitOverride = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
            IcRuleSelector.SelectPublished(fixture.Catalog, route, declaration, invalid)).Error;
        IcFileError explicitRequest = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
            IcRuleSelector.SelectPublished(fixture.Catalog, route with { RequestFacts = [key] }, declaration, invalid)).Error;

        Assert.Equal(declaration.Facts[key], selected.Facts[key]);
        Assert.Equal(new IcFileError(IcFileErrorCode.InvalidCompilation,
            new SourceMark(1, 1, declaration.SourcePath), "profile.v2.selection.stale"), implicitOverride);
        Assert.Equal(new IcFileError(IcFileErrorCode.InvalidField,
            fixture.Catalog.Ics[declaration.SourcePath].Bindings[declaration.BindingId].Mark, key), explicitRequest);
    }

    /// <summary>Option defaults retain their own scope and scalar type, distinct from settings.</summary>
    [Fact]
    public void OptionDefaultScopeAndBooleanValueArePreserved()
    {
        IcCatalogRoutePublication publication = fixture.Publications.First(static route => route.Axes.WorkflowId == ExperienceIds.StandardMerge);
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        IcFacts source = fixture.Catalog.Ics[declaration.SourcePath];
        IcRule rule = fixture.Catalog.Rules[source.Bindings[declaration.BindingId].RuleId];
        IcRulePlan plan = rule.Plans[declaration.PlanId];
        IcSetting.Toggle option = new("synthetic-toggle", false);
        IcRule changedRule = rule with { Plans = rule.Plans.SetItem(plan.Id, plan with { OptionDefaults = [option] }) };
        IcRuleCatalog changed = fixture.Catalog with { Rules = fixture.Catalog.Rules.SetItem(rule.Id, changedRule) };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(changed, [publication]);

        Assert.True(result.Succeeded);
        IcCatalogSelectedFacts selection = Assert.Single(result.Projection!.Routes).Selections[0];
        IcSetting.Toggle projected = Assert.IsType<IcSetting.Toggle>(Assert.Single(selection.Plan.OptionDefaults));
        Assert.Equal("synthetic-toggle", projected.Id);
        Assert.DoesNotContain(selection.Plan.Settings, static setting => setting.Id == "synthetic-toggle");
        Assert.Equal(IcFactValue.Boolean(false), projected.Default);
        Assert.Equal(IcFactValue.Boolean(false), selection.SelectionFacts["setting.synthetic-toggle"]);
        Assert.Equal(IcFactValue.Boolean(false), selection.SelectionFacts["option.synthetic-toggle"]);
    }

    /// <summary>A missing declared input produces a typed refusal rather than a key lookup exception.</summary>
    [Fact]
    public void MissingInputDeclarationIsRejected()
    {
        IcCatalogRoutePublication publication = fixture.Publications[0];
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        IcFacts source = fixture.Catalog.Ics[declaration.SourcePath];
        IcLayout layout = source.Layouts[declaration.LayoutId];
        IcRulePlan plan = fixture.Catalog.Rules[source.Bindings[declaration.BindingId].RuleId].Plans[declaration.PlanId];
        IcRuleCatalog changed = fixture.Catalog with
        {
            Ics = fixture.Catalog.Ics.SetItem(source.SourcePath, source with
            {
                Layouts = source.Layouts.SetItem(layout.Id, layout with { Inputs = layout.Inputs.Remove(plan.UsesInputs[0]) }),
            }),
        };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(changed, [publication]);

        Assert.False(result.Succeeded);
        Assert.Equal(IcCatalogIssueCode.SelectionRejected, Assert.Single(result.Issues).Code);
        Assert.Equal(IcFileErrorCode.InvalidField, result.Issues[0].SourceError!.Code);
    }

    /// <summary>Copied fact dictionaries do not allow the same selection to be published twice.</summary>
    [Fact]
    public void DuplicateSelectionValuesAreRejected()
    {
        IcCatalogRoutePublication publication = fixture.Publications[0];
        IcCatalogSelectionDeclaration selection = publication.Selections[0];
        IcCatalogSelectionDeclaration copy = selection with { Facts = selection.Facts.WithComparers(StringComparer.OrdinalIgnoreCase) };

        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog,
            [publication with { Selections = [selection, copy] }]);

        Assert.Null(result.Projection);
        Assert.Equal(IcCatalogIssueCode.DuplicateSelection, Assert.Single(result.Issues).Code);
    }

    /// <summary>Policy duplicates are errors even when their values are otherwise identical.</summary>
    [Fact]
    public void DuplicatePolicyRowsAreRejected()
    {
        IcCatalogProjection projection = Project();
        CanonicalCapabilityPolicySnapshot policy = fixture.Policy with { Routes = [.. fixture.Policy.Routes, fixture.Policy.Routes[0]] };

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(projection, policy);

        Assert.False(result.Succeeded);
        Assert.Empty(result.Routes);
        CapabilityRouteIdentity duplicate = fixture.Policy.Routes[0].Identity;
        IcCatalogIssue expected = new(IcCatalogIssueCode.DuplicatePolicy, new IcCatalogRouteAxes(
            duplicate.IcId, duplicate.WorkflowId, duplicate.IcCountVariant, duplicate.MapVariant));
        Assert.Equal(expected, Assert.Single(result.Issues, static issue => issue.Code == IcCatalogIssueCode.DuplicatePolicy));
        IcCatalogCompatibilityComparison.AssertIssues(
            [.. IcCatalogCompatibilityComparison.BaselineIssues, expected], result.Issues);
    }

    /// <summary>Malformed route tokens become typed errors at the existing Application identity boundary.</summary>
    [Fact]
    public void InvalidRouteAxesAreRejectedAsValues()
    {
        IcCatalogProjection projection = Project();
        IcCatalogRouteFacts route = projection.Routes[0] with { Axes = projection.Routes[0].Axes with { WorkflowId = "INVALID WORKFLOW" } };

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(projection with { Routes = [route] }, fixture.Policy);

        Assert.False(result.Succeeded);
        Assert.Empty(result.Routes);
        IcCatalogIssue expected = new(IcCatalogIssueCode.InvalidRouteAxes, route.Axes, Subject: "workflowId");
        Assert.Equal(expected, Assert.Single(result.Issues, static issue => issue.Code == IcCatalogIssueCode.InvalidRouteAxes));
        IcCatalogCompatibilityComparison.AssertIssues(
            [expected, .. fixture.Policy.Routes.Select(static row =>
                new IcCatalogIssue(IcCatalogIssueCode.PolicyRouteMissing, new IcCatalogRouteAxes(row.Identity.IcId,
                    row.Identity.WorkflowId, row.Identity.IcCountVariant, row.Identity.MapVariant)))], result.Issues);
    }
}
