// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares declared input recipes between frozen consumers and the temporary V2 capture helper.</summary>
public abstract partial class IcRuleOutputFixture
{
    internal static readonly ImmutableArray<NotRunPin> NotRunPins =
    [
        new("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-41-nt51925-ctrlram-fw141-single-tp-work-192k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-41-nt51925-ctrlram-fw200-single-tp-work-192k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-44-nt51925-ctrlram-fw141-single-full-flash-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-44-nt51925-ctrlram-fw200-single-full-flash-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-42-nt51925-ctrlram-fw141-cascade-tp-work-192k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-42-nt51925-ctrlram-fw200-cascade-tp-work-192k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-45-nt51925-ctrlram-fw141-cascade-full-flash-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-45-nt51925-ctrlram-fw200-cascade-full-flash-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", NotRunReason.InputsUnavailable),
        new("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", NotRunReason.InputsUnavailable),
    ];

    /// <summary>Builds only the intermediate explicitly required by a baseline recipe.</summary>
    private protected abstract Task<byte[]> BuildReferenceAsync(IcRuleInventoryRoute route, JsonElement recipe,
        Dictionary<string, string> paths, JsonElement baseBuild);

    internal static Dictionary<string, string> BindPaths(
        IcRuleInventoryRoute route, JsonElement recipe, PreparedInputs inputs, string workflow)
    {
        if (Text(recipe, "kind") == "native" && !recipe.TryGetProperty("bindings", out _))
        {
            if (workflow == ExperienceIds.CtrlRamReplace)
            {
                Dictionary<string, string> replacements = inputs.Paths.Where(static pair =>
                    pair.Key.StartsWith("replace-ctrlram-", StringComparison.Ordinal))
                    .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
                JsonElement execution = NativeExecutionRecipe(route, recipe);
                string reference = inputs.Paths.ContainsKey("reference-base") ? "reference-base"
                    : execution.ValueKind == JsonValueKind.Object && execution.TryGetProperty("tpBaseArtifactId", out JsonElement tpBase)
                        ? tpBase.GetString() ?? string.Empty : "tp-input";
                replacements.Add(CompositionSlotIds.ReplaceBase, inputs.Paths[reference]);
                return replacements;
            }
            return inputs.Paths.Where(static pair => pair.Key is "dp-input" or "tp-input" or "ldc-input" or
                "dp-ab-input" or "tp-a-input" or "tp-b-input")
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        }
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach (JsonElement binding in recipe.GetProperty("bindings").EnumerateArray())
        {
            string option = Text(binding, "option");
            if (option == "--mapping")
            {
                continue;
            }
            string slot = option switch
            {
                "--dp" => "dp-input",
                "--tp" => "tp-input",
                "--ldc" => "ldc-input",
                "--dp-ab" => "dp-ab-input",
                "--tp-a" => "tp-a-input",
                "--tp-b" => "tp-b-input",
                "--base" => CompositionSlotIds.ReplaceBase,
                "--ctrlram" => Text(binding, "slotId"),
                _ => throw new InvalidDataException($"Unknown recipe option: {option}"),
            };
            string name = binding.TryGetProperty("input", out JsonElement generated) ? generated.GetString() ?? string.Empty
                : option == "--ctrlram" ? Text(binding, "slotId") : Text(binding, "artifactId");
            paths.Add(slot, inputs.Paths[name]);
        }
        return paths;
    }

    internal static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    internal static Dictionary<string, JsonElement> Index(JsonElement rows, string key)
    {
        return rows.EnumerateArray().ToDictionary(row => Text(row, key), static row => row.Clone(), StringComparer.Ordinal);
    }

    internal static JsonElement ReadJson(params string[] path)
    {
        using FileStream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot(path));
        using JsonDocument document = JsonDocument.Parse(stream);
        return document.RootElement.Clone();
    }

    internal static string Text(JsonElement value, string property)
    {
        return value.GetProperty(property).GetString() ?? throw new InvalidDataException("Missing text: " + property);
    }

    internal enum NotRunReason
    {
        InputsUnavailable, InputIdentityMismatch, UnsupportedRecipe, HostPreparationFailed,
        IcSelectionFailed, IcCompileFailed, ExecutionFailed, NoRecipeSelection, FixtureFailure,
    }

    internal sealed record NotRunPin(string RouteId, NotRunReason Reason);
    internal sealed class OutputBytesUnavailableException(NotRunReason reason, string message) : Exception(message)
    {
        internal NotRunReason Reason => reason;
    }
}
