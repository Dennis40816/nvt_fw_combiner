// Copyright (c) 2026. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles;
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
    private readonly Lazy<Dictionary<string, CanonicalCapabilityPolicyRoute>> _policies;
    private readonly Lazy<BuiltInFirmwareSourceRefusal?> _declaredAssociation;
    private readonly Lazy<BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>> _postbuildProfiles;

    // One immutable normalization snapshot preserves Domain map/metadata identity.
    private readonly Lazy<BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>> _metadataFamilies;

    /// <summary>Per-IC end flag results; each is a pure function of this publication's catalog.</summary>
    internal ConcurrentDictionary<string, BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>> CtrlRamBaseNvtEndFlags { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Projects publication products from one captured catalog and its policy.</summary>
    internal IcBuiltInFirmwarePublication(IcRuleCatalog catalog, BuiltInIcTreeCapture capture,
        Lazy<CanonicalCapabilityPolicySnapshot> policy, ImmutableArray<IcCatalogRoutePublication> runtimePublications)
    {
        _catalog = catalog;
        _capture = capture;
        _policy = policy;
        RuntimePublications = runtimePublications;
        _features = new(() => new FeatureCatalog(_catalog.Ics.Values.SelectMany(static facts => facts.FeaturesByIc)));
        _policies = new(() => policy.Value.Routes.ToDictionary(static row => row.Identity.RouteId, StringComparer.Ordinal));
        _declaredAssociation = new(ValidateDeclaredAssociationCore, LazyThreadSafetyMode.ExecutionAndPublication);
        _postbuildProfiles = new(ProjectPostbuildProfiles, LazyThreadSafetyMode.ExecutionAndPublication);
        _metadataFamilies = new(ProjectMetadataFamilies, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Creates the missing-fact refusal after catalog admission.</summary>
    internal static BuiltInFirmwareSourceResult<T>.Refused Missing<T>(string fact)
    {
        return new(new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact));
    }

    /// <summary>Selects an exact current declaration with its admitted runtime facts.</summary>
    internal BuiltInFirmwareSourceResult<IcRuleSelection> SelectDynamicDeclaration(CapabilityRouteIdentity identity,
        IcCatalogSelectionDeclaration declaration, ImmutableDictionary<string, IcFactValue> runtimeFacts,
        out (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published)
    {
        published = default;
        if (ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(association);
        }
        if (FindDynamicPublication(identity) is not { } row ||
            row.Facts.FindSelection(declaration) is not { } selected || runtimeFacts.Count != selected.Declaration.Facts.Count)
        {
            return StaleDynamicSelection();
        }
        published = (row.Route, selected.Declaration);
        ImmutableDictionary<string, IcFactValue> changes = runtimeFacts.Except(selected.Declaration.Facts).ToImmutableDictionary();
        return changes.IsEmpty
            ? new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(selected.Selection)
            : IcRuleSelector.SelectPublished(_catalog, row.Route, selected.Declaration, changes) switch
            {
                IcFileResult<IcRuleSelection>.Success success =>
                    new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(success.Value),
                IcFileResult<IcRuleSelection>.Failure { Error.Subject: ProfileCompilationIssueCodes.SelectionStale } => StaleDynamicSelection(),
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
            CompilationIssues = [new CompositionIssue(ProfileCompilationIssueCodes.SelectionStale, "The declaration does not belong to the current IC selection.")],
        });
    }

    /// <summary>Explicit diagnostic publications, or default for the captured catalog publications.</summary>
    internal ImmutableArray<IcCatalogRoutePublication> RuntimePublications { get; }

    /// <summary>Shares one resolved feature catalog across queries on this publication.</summary>
    internal FeatureCatalog Features => _features.Value;

    /// <summary>Refuses a custom fill byte for an IC that turns merge fill off; the default byte always passes.</summary>
    internal CompositionIssue? RefuseMergeFill(string icId, string workflowId, byte? fillByte)
    {
        if (fillByte is null or GeneralMergeOutputInitializer.DefaultFillByte ||
            Features.IsEnabled(icId, FeatureScope.Plan, "NfcMergeFill"))
        {
            return null;
        }
        string only = $"0x{GeneralMergeOutputInitializer.DefaultFillByte:X2}";
        return new CompositionIssue(CompositionPlanningIssueCodes.MergeFillDisabled,
            $"NfcMergeFill is off for {icId}: {workflowId} accepts only the fill byte {only}.", "fill-byte",
            arguments: [only]);
    }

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
        bool complete = _catalog.PublishedRoutes.Length == _policy.Value.Routes.Count &&
            _catalog.PublishedRoutes.All(route => _policies.Value.TryGetValue(route.RouteId, out CanonicalCapabilityPolicyRoute? policy) &&
                MatchesAxes(route.Publication.Axes, policy.Identity));
        return complete ? null : new BuiltInFirmwareSourceRefusal(
            BuiltInFirmwareSourceRefusalKind.SelectionRejected, "Routes.CanonicalAssociation");
    }

    internal CanonicalCapabilityPolicyRoute? FindPolicy(CapabilityRouteIdentity identity)
    {
        return _policies.Value.TryGetValue(identity.RouteId, out CanonicalCapabilityPolicyRoute? policy) && policy.Identity == identity ? policy : null;
    }

    internal (IcPublishedRoute Route, IcCatalogRouteFacts Facts)? FindDynamicPublication(CapabilityRouteIdentity identity)
    {
        return _catalog.FindPublishedRoute(identity.RouteId) is { } row && MatchesAxes(row.Facts.Axes, identity)
            ? row : null;
    }

    private static bool MatchesAxes(IcCatalogRouteAxes axes, CapabilityRouteIdentity identity)
    {
        return axes.IcId == identity.IcId && axes.WorkflowId == identity.WorkflowId &&
            axes.IcCountVariant == identity.IcCountVariant && axes.MapVariant == identity.MapVariant;
    }
}
