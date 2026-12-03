using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.ExternalTools;
using FirmwareSources = NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Shares identity-only policy rebinding with the isolated V2 evidence host.</summary>
public sealed partial class CanonicalCapabilityCatalogMigrationTests
{
    // Frozen publication pins from the same V2 baseline as the embedded policy.
    internal const string V2PublicationSha256 =
        "da92589a56c6c0885529dac352b9762de32a631eca8f98e7028ccd50518fced7";
    internal const int V2PublicationLength = 524_341;

    internal static readonly (string Name, int Length, string Sha256)[] V2PublicationSections =
    [
        ("catalog", 341, "ad08567d9a31eab374ed860e83fa5a8ecac2c84a4858587a41c5424ea8eb890b"),
        ("static-routes", 108_496, "bd79eb2c64579f10aa1c7cbccd519d66151cbcdf0e5ab6f25f72e8727e4daf01"),
        ("dynamic-routes", 277_471, "ff8b4eabf4c481d777854e9e0e0e0b2d8fdc509b465750183b66cd8fc3390a53"),
        ("full-image-plans", 106_364, "3052ae411884f7c44713a18286360b2d4f1d410bf0c4bc97ab2c3f3c9dea2df9"),
        ("disclosure", 20_003, "d950b9463bd0fe11e96a8b2ca4a650448ff9aad0bdaa16beb1a5502c978d35be"),
        ("selector", 11_642, "5bdbc27ac9ba3b60337a34e6f204ac02ae7fbda9c82e5642ba8b6353168b0e14"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

    internal static CanonicalCapabilityPolicySnapshot LoadV2Policy()
    {
        // Frozen policy bytes from 13073b91b67a4d8542856747ca6310c6e5bb8833,
        // docs/contracts/canonical-capability-policy-v1.json; independent of the IC release pin.
        using Stream resource = typeof(CanonicalCapabilityCatalogMigrationTests).Assembly
            .GetManifestResourceStream("CanonicalCapabilityPolicy.v2-baseline.json")
            ?? throw new InvalidDataException("The frozen V2 policy resource is missing.");
        using MemoryStream bytes = new();
        resource.CopyTo(bytes);
        return BuiltInCanonicalCapabilityPolicy.Load(bytes.ToArray(),
            "dbd8a1b8f19b56f1dad4aa472b412bbe1bff4b2f5d0a6494e8f8bef9da3c739d");
    }

    internal static ICanonicalCapabilityCatalogSource CreateV2CatalogSource()
    {
        FirmwareSources.V2BuiltInFirmwareSource source = new();
        return CompositionHostServices.CreateCanonicalCapabilityCatalogSource(source,
            loadPolicy: () => RebindV2Policy(LoadV2Policy(), source));
    }

    internal static async Task<CompositionHostServices> CreateV2HostAsync(
        ExternalProcessorEnvironmentLoader environment, string localStateDirectory, CancellationToken cancellationToken)
    {
        FirmwareSources.V2BuiltInFirmwareSource source = new();
        CompositionHostServices host = CompositionHostServices.Create(environment,
            () => RebindV2Policy(LoadV2Policy(), source), localStateDirectory,
            builtInFirmwareSource: source);
        return (await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded
            ? host : throw new InvalidOperationException("The V2 baseline external environment did not load.");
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
