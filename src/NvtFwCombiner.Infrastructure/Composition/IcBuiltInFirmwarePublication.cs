// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

// Owns declaration-to-publication projection; runtime admission stays with the source.
/// <summary>Captured IC declarations projected into capability and metadata publication products.</summary>
internal sealed partial class IcBuiltInFirmwarePublication
{
    private readonly IcRuleCatalog _catalog;
    private readonly BuiltInIcTreeCapture _capture;
    private readonly Lazy<CanonicalCapabilityPolicySnapshot> _policy;
    private readonly Lazy<FeatureCatalog> _features;
    // Both results depend only on this publication's immutable catalog and policy.
    private readonly Lazy<BuiltInFirmwareSourceRefusal?> _declaredAssociation;
    private readonly Lazy<BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>> _postbuildProfiles;

    // One immutable normalization snapshot preserves Domain map/metadata identity.
    private readonly Lazy<BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>> _metadataFamilies;

    /// <summary>Projects publication products from one captured catalog and its policy.</summary>
    internal IcBuiltInFirmwarePublication(IcRuleCatalog catalog, BuiltInIcTreeCapture capture,
        Lazy<CanonicalCapabilityPolicySnapshot> policy, ImmutableArray<IcCatalogRoutePublication> runtimePublications)
    {
        _catalog = catalog;
        _capture = capture;
        _policy = policy;
        RuntimePublications = runtimePublications;
        _features = new(() => new FeatureCatalog(_catalog.Ics.Values.SelectMany(static facts => facts.FeaturesByIc)));
        _declaredAssociation = new(ValidateDeclaredAssociationCore, LazyThreadSafetyMode.ExecutionAndPublication);
        _postbuildProfiles = new(ProjectPostbuildProfiles, LazyThreadSafetyMode.ExecutionAndPublication);
        _metadataFamilies = new(ProjectMetadataFamilies, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Creates the missing-fact refusal after catalog admission.</summary>
    internal static BuiltInFirmwareSourceResult<T>.Refused Missing<T>(string fact)
    {
        return new(new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact));
    }

    /// <summary>Compares every declared identity, plan pin and selection fact.</summary>
    internal static bool SameDynamicDeclaration(IcCatalogSelectionDeclaration candidate, IcCatalogSelectionDeclaration declaration)
    {
        return candidate.SourcePath == declaration.SourcePath && candidate.BindingId == declaration.BindingId &&
            candidate.LayoutId == declaration.LayoutId && candidate.PlanId == declaration.PlanId &&
            candidate.V2PlanFingerprint == declaration.V2PlanFingerprint && candidate.Facts.Count == declaration.Facts.Count &&
            candidate.Facts.All(pair => declaration.Facts.TryGetValue(pair.Key, out IcFactValue? value) && value == pair.Value);
    }

    /// <summary>Selects an exact current declaration with its admitted runtime facts.</summary>
    internal BuiltInFirmwareSourceResult<IcRuleSelection> SelectDynamicDeclaration(CapabilityRouteIdentity identity,
        IcCatalogSelectionDeclaration declaration, ImmutableDictionary<string, IcFactValue> runtimeFacts)
    {
        if (ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(association);
        }
        IcRuleCatalog catalog = _catalog;
        IcPublishedRoute? row = FindDynamicPublication(identity);
        IcCatalogSelectionDeclaration? canonical = row?.Publication.Selections.FirstOrDefault(candidate =>
            SameDynamicDeclaration(candidate, declaration));
        return row is null || canonical is null || runtimeFacts.Count != canonical.Facts.Count
            ? StaleDynamicSelection()
            : IcRuleSelector.SelectPublished(catalog, row, canonical,
                runtimeFacts.Except(canonical.Facts).ToImmutableDictionary()) switch
            {
                IcFileResult<IcRuleSelection>.Success success =>
                    new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(success.Value),
                IcFileResult<IcRuleSelection>.Failure { Error.Subject: "profile.v2.selection.stale" } => StaleDynamicSelection(),
                IcFileResult<IcRuleSelection>.Failure
                {
                    Error.Subject:
                    nameof(IcCatalogIssueCode.SelectionIdentityMismatch) or nameof(IcCatalogIssueCode.WorkflowMismatch)
                } =>
                    Missing<IcRuleSelection>("Dynamic.ExactSelectedLayout"),
                IcFileResult<IcRuleSelection>.Failure failure => IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcRuleSelection>(failure.Error),
                _ => Missing<IcRuleSelection>("Dynamic.ExactSelectedLayout"),
            };
    }

    private static BuiltInFirmwareSourceResult<IcRuleSelection>.Refused StaleDynamicSelection()
    {
        return new(Missing<IcRuleSelection>("Dynamic.ExactPublishedSelection").Refusal with
        {
            CompilationIssues = [new CompositionIssue("profile.v2.selection.stale", "The declaration does not belong to the current IC selection.")],
        });
    }

    /// <summary>Explicit diagnostic publications, or default for the captured catalog publications.</summary>
    internal ImmutableArray<IcCatalogRoutePublication> RuntimePublications { get; }

    /// <summary>Shares one resolved feature catalog across queries on this publication.</summary>
    internal FeatureCatalog Features => _features.Value;

    /// <summary>Checks the exact captured catalog and canonical policy association.</summary>
    internal BuiltInFirmwareSourceRefusal? ValidateDeclaredAssociation()
    {
        return _declaredAssociation.Value;
    }

    private BuiltInFirmwareSourceRefusal? ValidateDeclaredAssociationCore()
    {
        if (!RuntimePublications.IsDefault)
        {
            return null;
        }
        ImmutableArray<IcPublishedRoute> routes = _catalog.PublishedRoutes;
        bool complete = routes.Length == _policy.Value.Routes.Count && routes.All(route =>
            _policy.Value.Routes.Any(policy => route.RouteId == policy.Identity.RouteId &&
                route.Publication.Axes == new IcCatalogRouteAxes(policy.Identity.IcId, policy.Identity.WorkflowId,
                    policy.Identity.IcCountVariant, policy.Identity.MapVariant)));
        return complete ? null : new BuiltInFirmwareSourceRefusal(
            BuiltInFirmwareSourceRefusalKind.SelectionRejected, "Routes.CanonicalAssociation");
    }

    /// <summary>Finds the publication with the exact route identity and axes.</summary>
    internal IcPublishedRoute? FindDynamicPublication(CapabilityRouteIdentity identity)
    {
        return _catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId &&
            route.Publication.Axes == new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant));
    }
}
