using System.Globalization;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Capabilities;

/// <summary>Loads the canonical capability decisions after exact source verification.</summary>
internal static class BuiltInCanonicalCapabilityPolicy
{
    internal const string RelativePath =
        "docs/contracts/canonical-capability-policy-v1.json";
    internal const string ExpectedSha256 =
        "2aec5c453594cd18c52cea6d8e2401252dcfc32c387c35e81cb43bdf7ee982f8";

    internal static CanonicalCapabilityPolicySnapshot Load()
    {
        return Load(
            File.ReadAllBytes(Path.Combine(
                AppContext.BaseDirectory,
                RelativePath.Replace('/', Path.DirectorySeparatorChar))),
            ExpectedSha256);
    }

    internal static CanonicalCapabilityPolicySnapshot Load(
        ReadOnlySpan<byte> bytes,
        string expectedSha256)
    {
        CanonicalCapabilityPolicyDocument document =
            PinnedJsonCatalogLoader.LoadExact(
                bytes,
                expectedSha256,
                "Built-in canonical capability policy",
                "Built-in canonical capability policy has an invalid empty document.",
                CanonicalCapabilityPolicyJsonContext.Default
                    .CanonicalCapabilityPolicyDocument);
        if (!StringComparer.Ordinal.Equals(document.SchemaVersion, "1.1") ||
            !StringComparer.Ordinal.Equals(
                document.CatalogId,
                "canonical-capability-policy") ||
            !StringComparer.Ordinal.Equals(document.CatalogVersion, "1.26.0") ||
            !IsIsoDate(document.IssuedOn) ||
            document.Routes is null ||
            document.Routes.Count == 0)
        {
            throw Invalid(
                "schemaVersion, catalogId, catalogVersion, issuedOn, or routes");
        }

        CanonicalCapabilityPolicyRoute[] routes =
        [
            .. document.Routes.Select(CreateRoute),
        ];
        return routes.Select(static route => route.Identity.RouteId)
            .Distinct(StringComparer.Ordinal).Count() != routes.Length
            ? throw Invalid("duplicate routeId")
            : new CanonicalCapabilityPolicySnapshot(
                document.CatalogId,
                document.CatalogVersion,
                CanonicalSha256.Compute(bytes),
                Array.AsReadOnly(routes));
    }

    private static CanonicalCapabilityPolicyRoute CreateRoute(
        CanonicalCapabilityRouteDocument source)
    {
        if (source.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge or
            ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralMerge))
        {
            throw Invalid("workflowId");
        }

        var identity = new CapabilityRouteIdentity(
            source.IcId,
            source.WorkflowId,
            source.IcCountVariant,
            source.MapVariant);
        if (!StringComparer.Ordinal.Equals(source.RouteId, identity.RouteId))
        {
            throw Invalid("routeId");
        }

        PinnedCapabilityDecision<T> Decision<T>(
            CanonicalCapabilityDecisionDocument? pin, string label, Func<string, T> parse)
            where T : struct, Enum
        {
            return pin is null || pin.RouteId != source.RouteId ||
                pin.CapabilityFingerprint != source.CapabilityFingerprint
                ? throw Invalid($"{label} pin")
                : new PinnedCapabilityDecision<T>(pin.DecisionId, pin.RouteId,
                    pin.CapabilityFingerprint, parse(pin.Value), pin.SourceReference);
        }

        return new CanonicalCapabilityPolicyRoute(identity, source.CapabilityFingerprint,
            Decision(source.Authoring, "authoring", static value => value switch
            {
                "available" => CapabilityAuthoringAvailability.Available,
                "unavailable" => CapabilityAuthoringAvailability.Unavailable,
                _ => throw Invalid("authoring value"),
            }),
            Decision(source.Publication, "publication", static value => value switch
            {
                "supported" => CapabilityPublicationStatus.Supported,
                "candidate" => CapabilityPublicationStatus.Candidate,
                "internal" => CapabilityPublicationStatus.Internal,
                "test-only" => CapabilityPublicationStatus.TestOnly,
                _ => throw Invalid("publication value"),
            }),
            Decision(source.Evidence, "evidence", static value => value switch
            {
                "direct-golden" => CapabilityEvidenceStatus.DirectGolden,
                "approved-alias" => CapabilityEvidenceStatus.ApprovedAlias,
                "synthetic-oracle" => CapabilityEvidenceStatus.SyntheticOracle,
                "contract-only" => CapabilityEvidenceStatus.ContractOnly,
                "missing" => CapabilityEvidenceStatus.Missing,
                _ => throw Invalid("evidence value"),
            }));
    }

    private static bool IsIsoDate(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _);
    }

    private static InvalidDataException Invalid(string field)
    {
        return new InvalidDataException(
            $"Built-in canonical capability policy has invalid {field}.");
    }
}

/// <summary>Generated metadata for the exact hash-pinned capability policy.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(CanonicalCapabilityPolicyDocument))]
internal sealed partial class CanonicalCapabilityPolicyJsonContext :
    JsonSerializerContext
{
}

internal sealed record CanonicalCapabilityPolicyDocument(
    [property: JsonPropertyName("schemaVersion")] string SchemaVersion,
    [property: JsonPropertyName("catalogId")] string CatalogId,
    [property: JsonPropertyName("catalogVersion")] string CatalogVersion,
    [property: JsonPropertyName("issuedOn")] string IssuedOn,
    [property: JsonPropertyName("routes")]
    IReadOnlyList<CanonicalCapabilityRouteDocument>? Routes);

internal sealed record CanonicalCapabilityRouteDocument(
    [property: JsonPropertyName("icId")] string IcId,
    [property: JsonPropertyName("workflowId")] string WorkflowId,
    [property: JsonPropertyName("icCountVariant")] string IcCountVariant,
    [property: JsonPropertyName("mapVariant")] string MapVariant,
    [property: JsonPropertyName("routeId")] string RouteId,
    [property: JsonPropertyName("capabilityFingerprint")]
    string CapabilityFingerprint,
    [property: JsonPropertyName("authoring")]
    CanonicalCapabilityDecisionDocument? Authoring,
    [property: JsonPropertyName("publication")]
    CanonicalCapabilityDecisionDocument? Publication,
    [property: JsonPropertyName("evidence")]
    CanonicalCapabilityDecisionDocument? Evidence);

internal sealed record CanonicalCapabilityDecisionDocument(
    [property: JsonPropertyName("decisionId")] string DecisionId,
    [property: JsonPropertyName("routeId")] string RouteId,
    [property: JsonPropertyName("capabilityFingerprint")]
    string CapabilityFingerprint,
    [property: JsonPropertyName("value")] string Value,
    [property: JsonPropertyName("sourceReference")] string SourceReference);
