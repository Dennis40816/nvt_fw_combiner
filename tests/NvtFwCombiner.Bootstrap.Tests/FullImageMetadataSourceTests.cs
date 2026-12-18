using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Independent pre-migration fact hashes and explicit target expectations for full-image view data.</summary>
public sealed class FullImageMetadataSourceTests
{
    /// <summary>All reviewed IC route pins match the formal IC inventory producers.</summary>
    [Fact]
    public void FullImageMigrationRoutePinsMatchExistingInventoryProducers()
    {
        BuiltInFirmwareCatalogBindings bindings = CompositionHostServices.CreateBuiltInFirmwareSource()
            .CreateCatalogBindings().Require();
        AssertRoutePinsMatchInventory(BuiltInCanonicalCapabilityPolicy.Load(), bindings);
    }

    private static void AssertRoutePinsMatchInventory(
        CanonicalCapabilityPolicySnapshot policy, BuiltInFirmwareCatalogBindings bindings)
    {
        Assert.Equal(95, policy.Routes.Count);
        List<(string RouteId, string Expected, string Actual)> actual = [];
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveDynamic = bindings.CreateDynamicRouteResolver();
        foreach (CanonicalCapabilityPolicyRoute route in policy.Routes)
        {
            string fingerprint = bindings.IsDynamicRoute(route.Identity)
                ? resolveDynamic(route.Identity).CapabilityFingerprint
                : bindings.ResolveCompiledRoute(route.Identity).CapabilityFingerprint;
            TestContext.Current.TestOutputHelper!.WriteLine($"FULL_IMAGE_PIN {route.Identity.RouteId} {route.CapabilityFingerprint} {fingerprint}");
            actual.Add((route.Identity.RouteId, route.CapabilityFingerprint, fingerprint));
        }
        Assert.All(actual, row => Assert.Equal(row.Expected, row.Actual));
    }
}
