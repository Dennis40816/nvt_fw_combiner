// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using FirmwareSources = NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap tests, UI smoke tests and the catalog probe: it needs no test framework.
internal static partial class BuiltInFirmwareComparisonTestSupport
{
    internal static CanonicalCapabilityPolicySnapshot LoadV2Policy()
    {
        // Frozen policy bytes from 13073b91b67a4d8542856747ca6310c6e5bb8833,
        // docs/contracts/canonical-capability-policy-v1.json; independent of the IC release pin.
        using Stream resource = typeof(BuiltInFirmwareComparisonTestSupport).Assembly
            .GetManifestResourceStream("CanonicalCapabilityPolicy.v2-baseline.json")
            ?? throw new InvalidDataException("The frozen V2 policy resource is missing.");
        using MemoryStream bytes = new();
        resource.CopyTo(bytes);
        return NvtFwCombiner.Infrastructure.Capabilities.BuiltInCanonicalCapabilityPolicy.Load(bytes.ToArray(),
            "dbd8a1b8f19b56f1dad4aa472b412bbe1bff4b2f5d0a6494e8f8bef9da3c739d");
    }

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
