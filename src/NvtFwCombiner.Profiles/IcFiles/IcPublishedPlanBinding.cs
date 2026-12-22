// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal enum IcPublishedPlanRefusalKind { SelectionNotDeclared, MissingFingerprint, FingerprintMismatch }

internal sealed record IcPublishedPlanRefusal(
    IcPublishedPlanRefusalKind Kind, string RouteId, string SourcePath,
    string BindingId, string LayoutId, string PlanId, string Expected, string Actual);

internal sealed record IcPublishedPlanAdmission(IcPublishedPlanBinding? Binding, IcPublishedPlanRefusal? Refusal);

internal enum IcPublishedPlanBindingKind { Exact, Runtime }

// The sole binding owner. A receipt or capability identity cannot stand in for
// the executable plan digest. Construction requires an exact declared selection.
internal sealed partial class IcPublishedPlanBinding
{
    private readonly IcRuleCatalog? _catalog;

    private IcPublishedPlanBinding(IcPublishedRoute route, IcCatalogSelectionDeclaration selection, string fingerprint,
        ImmutableDictionary<string, IcFactValue> selectionFacts, IcRuleCatalog? catalog, IcPublishedPlanBindingKind kind)
    {
        _catalog = catalog;
        Route = route;
        Selection = selection;
        PlanFingerprint = fingerprint;
        SelectionFacts = selectionFacts;
        Kind = kind;
    }

    internal IcPublishedRoute Route { get; }
    internal IcCatalogSelectionDeclaration Selection { get; }
    internal string PlanFingerprint { get; }
    internal IcPublishedPlanBindingKind Kind { get; }
    // Selector-expanded facts include its canonical defaults, unlike the authored facts.
    internal ImmutableDictionary<string, IcFactValue> SelectionFacts { get; }

    internal static IcPublishedPlanAdmission Admit(
        IcPublishedRoute route, IcCatalogSelectionDeclaration selection, CompositionPlan plan,
        ImmutableDictionary<string, IcFactValue>? selectionFacts = null, IcRuleCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(plan);
        string actual = CompiledComposition.FingerprintRulePlan(plan);
        IcPublishedPlanRefusalKind? kind = !route.Publication.Selections.Contains(selection)
            ? IcPublishedPlanRefusalKind.SelectionNotDeclared
            : selection.V2PlanFingerprint.Length == 0
            ? IcPublishedPlanRefusalKind.MissingFingerprint
            : !StringComparer.Ordinal.Equals(selection.V2PlanFingerprint, actual)
            ? IcPublishedPlanRefusalKind.FingerprintMismatch : null;
        return kind is { } refusal
            ? new IcPublishedPlanAdmission(null, new IcPublishedPlanRefusal(refusal, route.RouteId,
                selection.SourcePath, selection.BindingId, selection.LayoutId, selection.PlanId,
                selection.V2PlanFingerprint, actual))
            : new IcPublishedPlanAdmission(new IcPublishedPlanBinding(route, selection, actual,
                selectionFacts ?? selection.Facts, catalog, IcPublishedPlanBindingKind.Exact), null);
    }

    internal bool MatchesExact(string routeId, IcCatalogSelectedFacts facts)
    {
        return Kind == IcPublishedPlanBindingKind.Exact && Matches(routeId, facts);
    }

    internal bool Matches(string routeId, IcCatalogSelectedFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return _catalog is not null && ReferenceEquals(_catalog, facts.SourceCatalog) && Route.RouteId == routeId &&
            Selection.SourcePath == facts.Identity.Document.SourcePath &&
            Selection.BindingId == facts.Identity.BindingId && Selection.LayoutId == facts.Identity.LayoutId &&
            Selection.PlanId == facts.Identity.PlanId && SelectionFacts.Count == facts.SelectionFacts.Count &&
            SelectionFacts.All(pair => facts.SelectionFacts.TryGetValue(pair.Key, out IcFactValue? value) && pair.Value == value);
    }
}
