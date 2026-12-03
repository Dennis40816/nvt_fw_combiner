// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap and UI smoke tests: the shared support assembly has no Bootstrap dependency.
internal static class BuiltInFirmwareComparisonTestSupport
{
    internal static CanonicalCapabilityPolicySnapshot RebindV2Policy(
        CanonicalCapabilityPolicySnapshot policy, V2BuiltInFirmwareSource source)
    {
        BuiltInFirmwareCatalogBindings bindings = source.CreateCatalogBindings().Require();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveDynamic = bindings.CreateDynamicRouteResolver();
        return policy with
        {
            Routes = [.. policy.Routes.Select(row =>
            {
                string fingerprint = bindings.IsDynamicRoute(row.Identity)
                    ? resolveDynamic(row.Identity).CapabilityFingerprint : bindings.ResolveCompiledRoute(row.Identity).CapabilityFingerprint;
                return row with
                {
                    CapabilityFingerprint = fingerprint,
                    Authoring = Rebind(row.Authoring, fingerprint),
                    Publication = Rebind(row.Publication, fingerprint),
                    Evidence = Rebind(row.Evidence, fingerprint),
                };
            })],
        };
    }

    internal static PinnedCapabilityDecision<TValue> Rebind<TValue>(
        PinnedCapabilityDecision<TValue> decision, string fingerprint) where TValue : struct, Enum
    {
        return new PinnedCapabilityDecision<TValue>(decision.DecisionId, decision.RouteId,
            fingerprint, decision.Value, decision.SourceReference);
    }

    internal static async Task<CompositionHostServices> CreateHostAsync(
        bool useIc, CanonicalCapabilityPolicySnapshot v2Policy, CancellationToken cancellationToken)
    {
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        string state = IsolatedLocalState.CreateDirectory("ctrlram-host");
        CompositionHostServices host;
        if (useIc)
        {
            // The real factory and unchanged policy select IC; no diagnostic IC pin is supplied.
            host = CompositionHostServices.Create(environment, state);
        }
        else
        {
            V2BuiltInFirmwareSource source = new();
            CanonicalCapabilityPolicySnapshot policy = RebindV2Policy(v2Policy, source);
            host = CompositionHostServices.Create(environment, () => policy, state, builtInFirmwareSource: source);
        }
        CapabilityCatalogReloadResult reload = host.Catalog.Reload(cancellationToken);
        Assert.True(reload.Succeeded, string.Join("; ", reload.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded);
        return host;
    }
}
