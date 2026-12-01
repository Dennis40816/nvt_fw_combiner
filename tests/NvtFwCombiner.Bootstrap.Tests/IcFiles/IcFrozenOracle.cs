// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Owner search: reuse RepositoryPaths for repository fixtures and the existing
// comparison projections for semantics. Extend only test snapshot persistence;
// reject a second compiler, executor, naming renderer or firmware data store.
internal sealed record IcFrozenGroup(
    [property: JsonPropertyName("$schema")] string Schema,
    int SchemaVersion, string Group, ImmutableArray<IcFrozenRoute> Routes);

internal sealed record IcFrozenRoute(
    string RouteId, ImmutableArray<IcFrozenSelection> Selections, IcFrozenOutput Output);

internal sealed record IcFrozenSelection(
    string SelectionId, string PlanFingerprint, string OperationListDigest,
    string MemoryLayoutDigest, JsonElement Naming, JsonElement ReportBindings,
    string PostbuildCommandDigest, string ValidationDigest,
    ImmutableArray<IcFrozenRefusal> Refusals);

internal sealed record IcFrozenRefusal(string CaseId, ImmutableArray<string> Codes);

internal sealed record IcFrozenOutput(
    bool InputsUnavailable, ImmutableArray<IcFrozenOutputCase> Cases);

internal sealed record IcFrozenOutputCase(
    string CaseId, string InputDigest, long Length, string Sha256);

internal static class IcFrozenOracle
{
    internal const string SchemaName = "frozen-oracle.schema.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    internal static string DirectoryPath => RepositoryPaths.FromRepositoryRoot(
        "tests", "NvtFwCombiner.Bootstrap.Tests", "IcFiles", "Frozen");

    internal static string SelectionId(IcRuleInventorySelection selection)
    {
        return string.Join("|", selection.File, selection.Binding, selection.Layout, selection.Plan);
    }

    internal static ImmutableArray<IcFrozenGroup> Read()
    {
        Require(File.Exists(Path.Combine(DirectoryPath, SchemaName)), "Frozen schema is missing.");
        ImmutableArray<IcFrozenGroup>.Builder groups = ImmutableArray.CreateBuilder<IcFrozenGroup>();
        foreach (string path in Directory.EnumerateFiles(DirectoryPath, "*.json").Order(StringComparer.Ordinal))
        {
            if (Path.GetFileName(path) == SchemaName)
            {
                continue;
            }
            using StreamReader reader = File.OpenText(path);
            string text = reader.ReadToEnd();
            IcFrozenGroup group = Parse(text);
            Require(Path.GetFileNameWithoutExtension(path) == group.Group, "Frozen group filename differs from its identity.");
            groups.Add(group);
        }
        ImmutableArray<IcFrozenGroup> result = groups.ToImmutable();
        ValidateInventory(result, IcRuleRouteComparisonFixture.LoadRoutes());
        return result;
    }

    internal static IcFrozenGroup Parse(string text)
    {
        Require(!text.Contains('\r', StringComparison.Ordinal) && text.EndsWith('\n'), "Frozen data must use LF and a final newline.");
        Require(text.Count(static character => character == '\n') <= 400, "Frozen group exceeds 400 lines.");
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            RejectDuplicateProperties(document.RootElement);
            return document.RootElement.Deserialize<IcFrozenGroup>(Options)
                ?? throw new InvalidDataException("Frozen group is null.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Malformed frozen JSON contract.", error);
        }
    }

    internal static void ValidateInventory(
        ImmutableArray<IcFrozenGroup> groups, ImmutableArray<IcRuleInventoryRoute> inventory)
    {
        Require(inventory.Length == 94, "Expected the reviewed 94-route inventory.");
        Require(inventory.Sum(static route => route.Selections.Length) == 99, "Expected the reviewed 99-selection inventory.");
        Require(groups.Select(static group => group.Group).SequenceEqual(
            inventory.Select(static route => route.IcId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)),
            "Frozen groups are missing, extra, duplicated or unordered.");
        foreach (IcFrozenGroup group in groups)
        {
            Require(group.Schema == SchemaName && group.SchemaVersion == 1, "Unsupported frozen schema.");
            Require(!group.Routes.IsDefault, "Frozen routes are absent.");
            Require(group.Routes.Select(static route => route.RouteId).SequenceEqual(inventory
                .Where(route => route.IcId == group.Group).Select(static route => route.RouteId).Order(StringComparer.Ordinal)),
                "Frozen routes are missing, extra, duplicated or unordered; run the opt-in host capture.");
            foreach (IcFrozenRoute route in group.Routes)
            {
                IcRuleInventoryRoute declared = inventory.First(item => item.RouteId == route.RouteId);
                Require(!route.Selections.IsDefault && route.Selections.Select(static selection => selection.SelectionId)
                    .SequenceEqual(declared.Selections.Select(SelectionId).Order(StringComparer.Ordinal)),
                    "Frozen selections are missing, extra, duplicated or unordered.");
                foreach (IcFrozenSelection selection in route.Selections)
                {
                    ValidateSelection(selection);
                }
                ValidateOutput(route.Output);
            }
        }
    }

    private static void ValidateSelection(IcFrozenSelection selection)
    {
        Require(IsHash(selection.PlanFingerprint) && IsHash(selection.OperationListDigest) &&
            IsHash(selection.MemoryLayoutDigest) && IsHash(selection.PostbuildCommandDigest) &&
            IsHash(selection.ValidationDigest), "Frozen plan has a missing or malformed digest.");
        Require(selection.Naming.ValueKind == JsonValueKind.Object && selection.ReportBindings.ValueKind == JsonValueKind.Object,
            "Frozen naming and report bindings must be objects.");
        Require(!selection.Refusals.IsDefaultOrEmpty, "Frozen negative cases are absent.");
        string[] cases = [.. selection.Refusals.Select(static refusal => refusal.CaseId)];
        Require(cases.SequenceEqual(cases.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)),
            "Frozen negative cases are duplicated or unordered.");
        foreach (IcFrozenRefusal refusal in selection.Refusals)
        {
            Require(!string.IsNullOrWhiteSpace(refusal.CaseId) && !refusal.Codes.IsDefaultOrEmpty &&
                refusal.Codes.All(static code => !string.IsNullOrWhiteSpace(code)), "A negative case has no typed refusal codes.");
        }
    }

    private static void ValidateOutput(IcFrozenOutput output)
    {
        Require(!output.Cases.IsDefault, "Frozen output cases are absent.");
        Require(output.InputsUnavailable ? output.Cases.IsEmpty : !output.Cases.IsEmpty,
            "Unavailable inputs cannot carry output evidence; available inputs require a measured output.");
        string[] cases = [.. output.Cases.Select(static item => item.CaseId)];
        Require(cases.SequenceEqual(cases.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)),
            "Frozen output cases are duplicated or unordered.");
        foreach (IcFrozenOutputCase item in output.Cases)
        {
            Require(!string.IsNullOrWhiteSpace(item.CaseId) && IsHash(item.InputDigest) &&
                IsHash(item.Sha256) && item.Length > 0, "Frozen output evidence is incomplete.");
        }
    }

    internal static void AssertSame<T>(T expected, T actual)
    {
        Assert.Equal(Canonical(expected), Canonical(actual));
    }

    internal static JsonElement Element<T>(T value)
    {
        return JsonSerializer.SerializeToElement(value, Options);
    }

    internal static string Digest<T>(T value)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(value))));
    }

    internal static string Canonical<T>(T value)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            WriteCanonical(writer, Element(value));
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty property in value.EnumerateObject().OrderBy(static property => property.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement item in value.EnumerateArray())
                {
                    WriteCanonical(writer, item);
                }
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                value.WriteTo(writer);
                break;
            case JsonValueKind.Undefined:
            default:
                throw new InvalidDataException("Undefined frozen value.");
        }
    }

    private static void RejectDuplicateProperties(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach (JsonProperty property in value.EnumerateObject())
            {
                Require(names.Add(property.Name), "Duplicate frozen JSON property.");
                RejectDuplicateProperties(property.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in value.EnumerateArray())
            {
                RejectDuplicateProperties(item);
            }
        }
    }

    private static bool IsHash(string? value)
    {
        return value is { Length: 64 } && value.All(static character =>
            character is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    internal static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }
}
