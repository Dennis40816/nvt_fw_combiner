// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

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
    internal IcRuleCatalog? SourceCatalog { get; init; }
}

internal sealed record IcCatalogRouteFacts(
    IcCatalogRouteAxes Axes, ImmutableArray<IcCatalogSelectedFacts> Selections);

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
