// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static class IcCatalogProjector
{
    internal static IcCatalogProjectionResult Project(
        IcRuleCatalog catalog, IEnumerable<IcCatalogRoutePublication> publications)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(publications);
        ImmutableArray<IcCatalogIssue>.Builder issues = ImmutableArray.CreateBuilder<IcCatalogIssue>();
        ImmutableArray<IcCatalogRouteFacts>.Builder routes = ImmutableArray.CreateBuilder<IcCatalogRouteFacts>();
        HashSet<IcCatalogRouteAxes> seen = [];
        foreach (IcCatalogRoutePublication publication in publications)
        {
            if (!seen.Add(publication.Axes))
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.DuplicatePublication, publication.Axes));
                continue;
            }

            if (publication.Selections.IsEmpty)
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.MissingSelection, publication.Axes));
                continue;
            }

            ImmutableArray<IcCatalogSelectedFacts>.Builder selections = ImmutableArray.CreateBuilder<IcCatalogSelectedFacts>();
            List<IcCatalogSelectionDeclaration> selected = [];
            foreach (IcCatalogSelectionDeclaration declaration in publication.Selections)
            {
                if (selected.Any(previous => SameSelection(previous, declaration)))
                {
                    issues.Add(new IcCatalogIssue(IcCatalogIssueCode.DuplicateSelection,
                        publication.Axes, declaration.SourcePath, declaration.BindingId));
                    continue;
                }

                selected.Add(declaration);
                ProjectSelection(catalog, publication.Axes, declaration, selections, issues);
            }

            routes.Add(new IcCatalogRouteFacts(publication.Axes, selections.ToImmutable()));
        }

        // Ordering makes a stable projection; it never chooses a route or default.
        IcCatalogProjection projection = new(
            [.. catalog.Ics.Values.OrderBy(static ic => ic.SourcePath, StringComparer.Ordinal)
                .Select(static ic => new IcCatalogDocumentIdentity(ic.SourcePath,
                    [.. ic.IcIds.Order(StringComparer.Ordinal)]))],
            [.. routes.OrderBy(static route => route.Axes.IcId, StringComparer.Ordinal)
                .ThenBy(static route => route.Axes.WorkflowId, StringComparer.Ordinal)
                .ThenBy(static route => route.Axes.IcCountVariant, StringComparer.Ordinal)
                .ThenBy(static route => route.Axes.MapVariant, StringComparer.Ordinal)]);
        return new IcCatalogProjectionResult(issues.Count == 0 ? projection : null, issues.ToImmutable());
    }

    private static void ProjectSelection(
        IcRuleCatalog catalog, IcCatalogRouteAxes axes, IcCatalogSelectionDeclaration declaration,
        ImmutableArray<IcCatalogSelectedFacts>.Builder selections, ImmutableArray<IcCatalogIssue>.Builder issues)
    {
        IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(
            catalog, axes.IcId, declaration.BindingId, declaration.Facts);
        if (result is IcFileResult<IcRuleSelection>.Failure failure)
        {
            issues.Add(new IcCatalogIssue(IcCatalogIssueCode.SelectionRejected,
                axes, declaration.SourcePath, declaration.BindingId, failure.Error));
            return;
        }

        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)result).Value;
        IcRule rule = catalog.Rules[selection.Binding.RuleId];
        if (SelectionIdentityIssue(catalog, axes, declaration, selection) is { } identityIssue)
        {
            issues.Add(identityIssue);
            return;
        }

        IcPlanBinding link = selection.Binding.Plans.First(item =>
            item.LayoutId == selection.Layout.Id && item.PlanId == selection.Plan.Id);
        string? missingInput = selection.Plan.UsesInputs.FirstOrDefault(id => !selection.Layout.Inputs.ContainsKey(id));
        if (missingInput is not null)
        {
            issues.Add(new IcCatalogIssue(IcCatalogIssueCode.SelectionRejected, axes, declaration.SourcePath,
                missingInput, new IcFileError(IcFileErrorCode.DanglingReference, selection.Plan.Mark, missingInput)));
            return;
        }

        IcCatalogDocumentIdentity document = new(selection.Ic.SourcePath,
            [.. selection.Ic.IcIds.Order(StringComparer.Ordinal)]);
        selections.Add(new IcCatalogSelectedFacts(
            new IcCatalogDeclarationIdentity(document, axes.IcId, selection.Binding.Id,
                selection.Binding.RuleId, selection.Layout.Id, selection.Plan.Id, link.NamingId),
            selection.Ic.Topology, selection.Binding, rule.IcRefs, selection.Layout, selection.Plan, selection.Naming,
            [.. selection.Plan.UsesInputs
                .Where(id => !IcContractProjector.IsNotAnInput(selection, id))
                .Select(id => selection.Layout.Inputs[id])],
            [.. ProjectOptions(selection.Plan.Settings, IcCatalogOptionScope.Setting),
                .. ProjectOptions(selection.Plan.OptionDefaults, IcCatalogOptionScope.Option)],
            selection.Facts,
            [.. selection.Binding.Variants.SelectMany(static variant => variant.Cases)
                .Where(item => item.LayoutId == selection.Layout.Id).Select(static item => item.When)])
        {
            SourceCatalog = catalog,
            Declaration = declaration,
            Selection = selection,
        });
    }

    internal static IcCatalogIssue? SelectionIdentityIssue(
        IcRuleCatalog catalog, IcCatalogRouteAxes axes, IcCatalogSelectionDeclaration declaration, IcRuleSelection selection)
    {
        return selection.Ic.SourcePath != declaration.SourcePath || selection.Layout.Id != declaration.LayoutId ||
            selection.Plan.Id != declaration.PlanId || !catalog.Rules[selection.Binding.RuleId].IcRefs.Contains(axes.IcId, StringComparer.Ordinal)
            ? new IcCatalogIssue(IcCatalogIssueCode.SelectionIdentityMismatch, axes, declaration.SourcePath, declaration.BindingId)
            : selection.Plan.Kind != axes.WorkflowId
            ? new IcCatalogIssue(IcCatalogIssueCode.WorkflowMismatch, axes, declaration.SourcePath, selection.Plan.Kind) : null;
    }

    private static ImmutableArray<IcCatalogOption> ProjectOptions(
        ImmutableArray<IcSetting> settings, IcCatalogOptionScope scope)
    {
        return [.. settings.OrderBy(static setting => setting.Id, StringComparer.Ordinal)
            .Select(setting => new IcCatalogOption(scope, setting.Id, setting.Type,
                setting.Default, setting.Values, setting.MinimumLength, setting.MaximumLength))];
    }

    internal static bool SameSelection(IcCatalogSelectionDeclaration left, IcCatalogSelectionDeclaration right)
    {
        return left.SourcePath == right.SourcePath && left.BindingId == right.BindingId &&
            left.LayoutId == right.LayoutId && left.PlanId == right.PlanId && left.Facts.Count == right.Facts.Count &&
            left.Facts.All(pair => right.Facts.TryGetValue(pair.Key, out IcFactValue? value) && pair.Value == value);
    }
}

// These are read-only projections, not a second catalog, compiler, or support
// authority. The publication owner must explicitly supply every route/selection.
internal sealed record IcCatalogRouteAxes(
    string IcId, string WorkflowId, string IcCountVariant, string MapVariant);

internal sealed record IcCatalogSelectionDeclaration(
    string SourcePath, string BindingId, string LayoutId, string PlanId,
    ImmutableDictionary<string, IcFactValue> Facts)
{
    // Empty is an ungenerated declaration, never an admitted plan identity.
    internal string V2PlanFingerprint { get; init; } = string.Empty;
}

internal sealed record IcCatalogRoutePublication(
    IcCatalogRouteAxes Axes, ImmutableArray<IcCatalogSelectionDeclaration> Selections);

// Declaration identity only. This is not a content hash or a trust admission.
internal sealed record IcCatalogDocumentIdentity(string SourcePath, ImmutableArray<string> IcIds);

internal sealed record IcCatalogDeclarationIdentity(
    IcCatalogDocumentIdentity Document, string IcId, string BindingId,
    string RuleId, string LayoutId, string PlanId, string NamingId);

internal enum IcCatalogOptionScope { Setting, Option }

internal sealed record IcCatalogOption(
    IcCatalogOptionScope Scope, string Id, string Type, IcFactValue? Default,
    ImmutableArray<string> Values, long? MinimumLength, long? MaximumLength);

internal sealed record IcCatalogSelectedFacts(
    IcCatalogDeclarationIdentity Identity, IcTopology? Topology,
    IcRuleBinding Binding, ImmutableArray<string> RuleIcRefs,
    IcLayout Layout, IcRulePlan Plan, IcNaming Naming,
    ImmutableArray<IcInput> Inputs, ImmutableArray<IcCatalogOption> Options,
    ImmutableDictionary<string, IcFactValue> SelectionFacts,
    ImmutableArray<IcWhen> VariantConditions)
{
    // Equality evidence is valid only for this immutable projection's source snapshot.
    internal required IcRuleCatalog SourceCatalog { get; init; }
    internal required IcCatalogSelectionDeclaration Declaration { get; init; }
    internal required IcRuleSelection Selection { get; init; }
}

internal sealed record IcCatalogRouteFacts(
    IcCatalogRouteAxes Axes, ImmutableArray<IcCatalogSelectedFacts> Selections)
{
    internal IcCatalogSelectedFacts? FindSelection(IcCatalogSelectionDeclaration declaration)
    {
        return Selections.FirstOrDefault(item => IcCatalogProjector.SameSelection(item.Declaration, declaration) &&
            item.Declaration.V2PlanFingerprint == declaration.V2PlanFingerprint);
    }
}

internal sealed record IcCatalogProjection(
    ImmutableArray<IcCatalogDocumentIdentity> Documents,
    ImmutableArray<IcCatalogRouteFacts> Routes);

internal enum IcCatalogIssueCode
{
    DuplicatePublication,
    MissingSelection,
    SelectionRejected,
    SelectionIdentityMismatch,
    WorkflowMismatch,
    DuplicateSelection,
    MissingPolicy,
    PolicyRouteMissing,
    DuplicatePolicy,
    UnknownIntegrity,
    InvalidRouteAxes,
}

internal sealed record IcCatalogIssue(
    IcCatalogIssueCode Code, IcCatalogRouteAxes Axes,
    string? SourcePath = null, string? Subject = null, IcFileError? SourceError = null);

internal sealed record IcCatalogProjectionResult(
    IcCatalogProjection? Projection, ImmutableArray<IcCatalogIssue> Issues)
{
    internal bool Succeeded => Projection is not null && Issues.IsEmpty;
}
