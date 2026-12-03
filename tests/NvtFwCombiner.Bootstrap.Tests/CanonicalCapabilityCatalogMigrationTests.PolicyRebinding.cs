using NvtFwCombiner.Application.Capabilities;
using FirmwareSources = NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Shares identity-only policy rebinding with the isolated V2 evidence host.</summary>
public sealed partial class CanonicalCapabilityCatalogMigrationTests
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
