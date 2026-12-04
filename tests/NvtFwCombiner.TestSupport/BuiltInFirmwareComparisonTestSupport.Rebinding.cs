// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using FirmwareSources = NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap tests, UI smoke tests and the catalog probe: it needs no test framework.
internal static partial class BuiltInFirmwareComparisonTestSupport
{
    internal static CanonicalCapabilityPolicySnapshot RebindV2Policy(
        CanonicalCapabilityPolicySnapshot policy, FirmwareSources.V2BuiltInFirmwareSource source)
    {
        FirmwareSources.BuiltInFirmwareCatalogBindings bindings = source.CreateCatalogBindings().Require();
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
}
