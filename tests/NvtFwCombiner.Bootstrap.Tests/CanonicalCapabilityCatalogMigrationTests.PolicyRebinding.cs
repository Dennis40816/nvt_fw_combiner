using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;
using FirmwareSources = NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Shares identity-only policy rebinding with the isolated V2 evidence host.</summary>
public sealed partial class CanonicalCapabilityCatalogMigrationTests
{
    // Frozen publication pins from the same V2 baseline as the embedded policy.
    // 2026-12-13 item 44 (ADR 0099): the retired General Replace route leaves dynamic-routes,
    // disclosure and selector; catalog changes only dynamic-route.count (87 -> 86).
    internal const string V2PublicationSha256 =
        "8662055da19625da5d6b9ef3767cba61bcc4470533370fcf4b022fe197d8c911";
    internal const int V2PublicationLength = 516_650;

    internal static readonly (string Name, int Length, string Sha256)[] V2PublicationSections =
    [
        ("catalog", 341, "961c1eda5cc38247fb35885e9905784e997494e0dc47beeb8282f19302170461"),
        ("static-routes", 108_496, "bd79eb2c64579f10aa1c7cbccd519d66151cbcdf0e5ab6f25f72e8727e4daf01"),
        ("dynamic-routes", 270_086, "c654b0be7bc4ea47bdcb1170e6115d3f3e45a6a41c99bdca7fb8a6df7feaf6c3"),
        ("full-image-plans", 106_364, "3052ae411884f7c44713a18286360b2d4f1d410bf0c4bc97ab2c3f3c9dea2df9"),
        ("disclosure", 19_960, "a91d036ce01c9a8f0603db1a97287f10fc74c7976073861bba09e52e65b11995"),
        ("selector", 11_379, "eb45011409715238b33182248638e46ed59fe7a37dc2d0a2b9ff32785b798084"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

    internal const string RetiredRouteId =
        "route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k";

    internal static CanonicalCapabilityPolicySnapshot LoadV2Policy()
    {
        // Frozen policy bytes from 13073b91b67a4d8542856747ca6310c6e5bb8833,
        // docs/contracts/canonical-capability-policy-v1.json; independent of the IC release pin.
        using Stream resource = typeof(CanonicalCapabilityCatalogMigrationTests).Assembly
            .GetManifestResourceStream("CanonicalCapabilityPolicy.v2-baseline.json")
            ?? throw new InvalidDataException("The frozen V2 policy resource is missing.");
        using MemoryStream bytes = new();
        resource.CopyTo(bytes);
        const string sourceSha256 = "dbd8a1b8f19b56f1dad4aa472b412bbe1bff4b2f5d0a6494e8f8bef9da3c739d";
        byte[] original = bytes.ToArray();
        if (PinnedJsonCatalogLoader.ComputeSha256(original) != sourceSha256)
        {
            throw new InvalidDataException("The frozen V2 policy resource changed.");
        }

        JsonNode document = JsonNode.Parse(original)!;
        JsonArray routes = document["routes"]!.AsArray();
        _ = routes.Remove(routes.Single(static route => route!["routeId"]!.GetValue<string>() == RetiredRouteId));
        byte[] active = JsonSerializer.SerializeToUtf8Bytes(document);
        CanonicalCapabilityPolicySnapshot loaded = BuiltInCanonicalCapabilityPolicy.Load(
            active, PinnedJsonCatalogLoader.ComputeSha256(active));
        return loaded.Routes.Count(static route => Item44SourceRebinds.ContainsKey(route.Identity.RouteId))
            != Item44SourceRebinds.Count
            ? throw new InvalidDataException("The frozen V2 policy lacks an item 44 rebound route.")
            : loaded with
            {
                SourceSha256 = sourceSha256,
                Routes = [.. loaded.Routes.Select(ApplyItem44SourceRebind)],
            };
    }

    // Item 44 removed the General Replace map from the shared NT51926 CtrlRAM Replace family file.
    // The V2 source reads that file, so these source-bound fingerprints change. The frozen bytes stay.
    private static readonly Dictionary<string, (string Frozen, string Current)> Item44SourceRebinds = new(StringComparer.Ordinal)
    {
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k"] = (
            "115062e83f6b5ee98a33968c23370ff73b0f5d8064ad2979622d9df7fba62b53",
            "77b1b7750482b1c96c1ce563948f35827ef1a49456d0cf644cd86b837b4ed50e"),
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k"] = (
            "8449cbbf85ba07a720e3341900a6da538baef532be2b0598318052513d4199a1",
            "30172c3be026f90b679e9a54cf0eb6b3a679b05c19d0b6481a9a397daa1ffd0c"),
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k"] = (
            "583cf8e29bcaf386f677172178e660f6b5e21303b4b578ce840929c4c5f21289",
            "a15d17107341b6cf44fdbc58c3273d5afe03f6113305d7eac4b5a159cf59324b"),
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k"] = (
            "9192e2780f356856dc9ca3aee732337fa5d1ab76a9563b3bbf721f0cb6ac6abf",
            "ad6d997060693bb52a77aae2ba8baeae44811b63ad8f0e36e92acb15d046ca89"),
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k"] = (
            "a7a6a6842a50c41d064b8c913948b6b3626d356cd6c96f999593d5638eda9983",
            "d1a20927ff56c7c31e03a09c0fbf882f73366dc6977cf63c85552e3af2039bcf"),
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k"] = (
            "4395710b4642e85ed061b255684031440f3017fd81568dcbb1e8a5ec768d5aa6",
            "2e161be58886e31e6120e7c4c997064d392e476c8a95be94be6233c729c587e6"),
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k"] = (
            "95a9f5fd89f48cf24613c9720bf6a99a537967095a2727b0feb5a1a959daadcf",
            "3bcd42e29d6ff6c3a2d61c5461713c37d0fe697ba03ad39485f71359bb489385"),
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k"] = (
            "33c9aa3ab9f9925609c7689c5ba928411549fb78ce4ea2b7413d1f85627a31ed",
            "befba2363187a8965cada27fe71cbb6a142d0efe0858492eb222275955e708a3"),
    };

    private static CanonicalCapabilityPolicyRoute ApplyItem44SourceRebind(CanonicalCapabilityPolicyRoute route)
    {
        return Item44SourceRebinds.TryGetValue(route.Identity.RouteId, out (string Frozen, string Current) pin)
            ? RebindFrozenPin(route, pin.Frozen, pin.Current)
            : route;
    }

    private static CanonicalCapabilityPolicyRoute RebindFrozenPin(
        CanonicalCapabilityPolicyRoute route, string frozen, string current)
    {
        return route.CapabilityFingerprint != frozen
            ? throw new InvalidDataException($"The frozen V2 pin of {route.Identity.RouteId} changed.")
            : route with
            {
                CapabilityFingerprint = current,
                Authoring = Rebind(route.Authoring, current),
                Publication = Rebind(route.Publication, current),
                Evidence = Rebind(route.Evidence, current),
            };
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
        return BuiltInFirmwareComparisonTestSupport.RebindV2Policy(policy, source);
    }

    internal static PinnedCapabilityDecision<TValue> Rebind<TValue>(
        PinnedCapabilityDecision<TValue> decision, string fingerprint) where TValue : struct, Enum
    {
        return BuiltInFirmwareComparisonTestSupport.Rebind(decision, fingerprint);
    }
}
