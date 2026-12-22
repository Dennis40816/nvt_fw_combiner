using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

internal sealed partial class IcTreeResourceFixture
{
    /// <summary>The embedded IC tree with one optional feature switched off.</summary>
    internal static NvtFwCombiner.Infrastructure.Composition.IcBuiltInFirmwareSource TurnedOff(string id, string scopes, string ics)
    {
        string declared = $"id: \"{id}\"\n    owner: \"NVT\"\n    scopes: {scopes}\n    ics: {ics}\n    default: ";
        return Changed(declared + "true", declared + "false", "catalog/customizations.yaml");
    }

    // CtrlRAM Replace fingerprints include the whole IC tree, so a changed tree loads only with re-pinned policy rows.
    internal static CanonicalCapabilityPolicySnapshot RepinnedPolicy(
        NvtFwCombiner.Infrastructure.Composition.IcBuiltInFirmwareSource source)
    {
        BuiltInFirmwareCatalogBindings bindings = source.CreateDeferredCatalogBindings();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> dynamicRoute = bindings.CreateDynamicRouteResolver();
        CanonicalCapabilityPolicySnapshot shipped = bindings.LoadPolicy();
        return shipped with
        {
            Routes = [.. shipped.Routes.Select(route =>
            {
                string current = bindings.IsDynamicRoute(route.Identity)
                    ? dynamicRoute(route.Identity).CapabilityFingerprint
                    : bindings.ResolveCompiledRoute(route.Identity).CapabilityFingerprint;
                return current == route.CapabilityFingerprint ? route : new CanonicalCapabilityPolicyRoute(route.Identity,
                    current, Repin(route.Authoring, current), Repin(route.Publication, current), Repin(route.Evidence, current));
            })],
        };

        static PinnedCapabilityDecision<T> Repin<T>(PinnedCapabilityDecision<T> decision, string fingerprint)
            where T : struct, Enum
        {
            return new(decision.DecisionId, decision.RouteId, fingerprint, decision.Value, decision.SourceReference);
        }
    }
}
