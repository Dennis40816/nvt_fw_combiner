// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete IC-rule outputs against the frozen g.0 capture without promoting product equality.</summary>
public sealed partial class IcRuleOutputBytesTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    // Owner search: reuse output_baseline.py/recipes.json for input data;
    // IcRuleCompiler for rule semantics; the comparison fixture for host facts;
    // CompositionRunService.ForRuleRun for execution and the real staged host.
    // Extend only test orchestration and diagnostics; reject a second byte executor.
    // The exact twelve routes whose frozen capture has no input set. A route that gains inputs must leave this list.
    private static readonly ImmutableArray<NotRunPin> NotRunPins =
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

    /// <summary>Every policy route has a failing or measured byte disposition, including unavailable inputs.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public async Task EveryRouteOutputMatchesG0OrProductAsync()
    {
        await MeasureAllRoutesAsync();
    }

    private async Task MeasureAllRoutesAsync()
    {
        JsonElement baseline = ReadJson("docs", "references", "g0-output-baseline", "baseline.json");
        JsonElement recipes = ReadJson("docs", "references", "g0-output-baseline", "recipes.json");
        Dictionary<string, JsonElement> captures = Index(baseline.GetProperty("routes"), "route_id");
        Dictionary<string, JsonElement> declarations = Index(recipes.GetProperty("recipes"), "routeId");
        ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
        string[] policyIds = [.. products.Policy.Routes.Select(static route => route.Identity.RouteId).Order(StringComparer.Ordinal)];
        Assert.Equal(1, baseline.GetProperty("header").GetProperty("schema_version").GetInt32());
        Assert.Equal(2, recipes.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(90, policyIds.Length);
        // The frozen g.0 capture keeps the four retired Standard capacity routes; they are history, not measured routes.
        string[] retired = IcRuleRouteComparisonFixture.RetiredStandardRouteIds();
        Assert.Equal(4, retired.Length);
        Assert.Empty(policyIds.Intersect(retired, StringComparer.Ordinal));
        string[] frozenIds = [.. policyIds.Concat(retired).Order(StringComparer.Ordinal)];
        Assert.Equal(frozenIds, captures.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(frozenIds, declarations.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(policyIds, inventory.Select(static route => route.RouteId).Order(StringComparer.Ordinal));
        List<string> failures = [];
        List<NotRunPin> observedPins = [];
        foreach (IcRuleInventoryRoute route in inventory.OrderBy(static route => route.RouteId, StringComparer.Ordinal))
        {
            ByteResult result;
            try
            {
                using TempWorkspace workspace = TempWorkspace.Create("ic-output-bytes");
                JsonElement recipe = declarations[route.RouteId];
                Assert.Equal(products.Policy.Routes.First(row => row.Identity.RouteId == route.RouteId).CapabilityFingerprint,
                    Text(recipe, "capabilityFingerprint"));
                result = await MeasureRouteAsync(route, recipe, captures[route.RouteId], workspace);
            }
            catch (OutputBytesUnavailableException error)
            {
                result = new ByteResult("NOT-RUN", error.Reason, error.Message);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
                InvalidOperationException or ArgumentException or KeyNotFoundException or OverflowException or
                IcBindingException or Xunit.Sdk.XunitException)
            {
                // Retain every other route's evidence; a fixture failure is never a passing disposition.
                result = new ByteResult("NOT-RUN", NotRunReason.FixtureFailure,
                    $"{error.GetType().Name}: {error.Message}");
            }

            string line = $"{route.RouteId} | {result.Status} | {result.Reason?.ToString() ?? "measured"} | {result.Detail}";
            output.WriteLine(line);
            if (result.Status == "NOT-RUN" && result.Reason is { } reason &&
                NotRunPins.Contains(new NotRunPin(route.RouteId, reason)))
            {
                observedPins.Add(new NotRunPin(route.RouteId, reason));
            }
            else if (result.Status is "NOT-RUN" or "BYTES-DIFF")
            {
                failures.Add(line);
            }
        }

        output.WriteLine(products.DescribeCompilationCounts());
        Assert.Equal(NotRunPins.OrderBy(static pin => pin.RouteId, StringComparer.Ordinal),
            observedPins.OrderBy(static pin => pin.RouteId, StringComparer.Ordinal));
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private async Task<ByteResult> MeasureRouteAsync(
        IcRuleInventoryRoute route, JsonElement recipe, JsonElement capture, TempWorkspace workspace)
    {
        PreparedInputs inputs = await PrepareInputsAsync(route, recipe, capture, workspace);
        PreparedProduct product = await PrepareProductAsync(route, recipe, inputs);
        List<ByteResult> measured = [];
        foreach (IcRuleInventorySelection seed in route.Selections)
        {
            if (!RecipeApplies(products.Catalog, seed, product))
            {
                output.WriteLine($"selection | {route.RouteId} | {seed.Binding} | recipe-not-applicable");
                continue;
            }
            try
            {
                IcCompiledRulePlan candidate = CompileCandidate(route, seed, product);
                byte[] actual = await ExecuteAsync(product, candidate.Plan);
                bool hasBaseline = Text(capture, "status") == "ok";
                JsonElement expected = hasBaseline ? Assert.Single(capture.GetProperty("outputs").EnumerateArray()) : default;
                ByteResult result;
                if (hasBaseline && MatchesCapture(expected, actual))
                {
                    result = new ByteResult("BYTES-EQUAL", null, $"length={actual.Length}; sha256={Hash(actual)}");
                }
                else
                {
                    string expectedIdentity = hasBaseline
                        ? $"g0.length={expected.GetProperty("size").GetInt64()}; g0.sha256={Text(expected, "sha256")}; "
                        : "no recorded g0 output; ";
                    try
                    {
                        byte[] referenceOutput = product.Output ?? await ExecuteAsync(product, product.Composition.Plan);
                        product = product with { Output = referenceOutput };
                        string differences = DescribeDifferences(referenceOutput, actual);
                        bool productEqual = referenceOutput.AsSpan().SequenceEqual(actual);
                        result = new ByteResult(!hasBaseline && productEqual ? "PRODUCT-EQUAL" : "BYTES-DIFF", null,
                            $"{expectedIdentity}actual.length={actual.Length}; actual.sha256={Hash(actual)}; " +
                            $"product.sha256={Hash(referenceOutput)}; {differences}");
                    }
                    catch (Exception error) when (hasBaseline && (error is OutputBytesUnavailableException or
                        Xunit.Sdk.XunitException or IOException or InvalidDataException or InvalidOperationException or ArgumentException))
                    {
                        // A failed diagnostic rerun cannot erase the already measured baseline difference.
                        NotRunReason reason = error is OutputBytesUnavailableException unavailable
                            ? unavailable.Reason : NotRunReason.FixtureFailure;
                        result = new ByteResult("BYTES-DIFF", null,
                            $"{expectedIdentity}actual.length={actual.Length}; actual.sha256={Hash(actual)}; " +
                            $"product diagnostic NOT-RUN {reason}: {error.Message}; offsets unavailable");
                    }
                }
                measured.Add(result);
                output.WriteLine($"selection | {route.RouteId} | {seed.Binding} | {seed.Layout} | {seed.Plan} | {result.Status} | {result.Detail}");
            }
            catch (OutputBytesUnavailableException error)
            {
                measured.Add(new ByteResult("NOT-RUN", error.Reason, $"{seed.Binding}: {error.Message}"));
            }
            catch (Exception error) when (error is IcBindingException or InvalidOperationException or ArgumentException or
                InvalidDataException or Xunit.Sdk.XunitException or KeyNotFoundException or OverflowException or IOException)
            {
                measured.Add(new ByteResult("NOT-RUN", NotRunReason.FixtureFailure,
                    $"{seed.Binding}: {error.GetType().Name}: {error.Message}"));
            }
        }

        return measured.FirstOrDefault(static result => result.Status == "BYTES-DIFF") ??
            measured.FirstOrDefault(static result => result.Status == "NOT-RUN") ??
            (measured.Count == 0 ? new ByteResult("NOT-RUN", NotRunReason.NoRecipeSelection, "No inventory selection admits these recipe inputs.")
                : new ByteResult(measured.All(static result => result.Status == "BYTES-EQUAL") ? "BYTES-EQUAL" : "PRODUCT-EQUAL",
                    null, $"selections={measured.Count}; inventory={route.Selections.Length}; input-kind={Text(recipe, "kind")}"));
    }

    private static Dictionary<string, JsonElement> Index(JsonElement rows, string key)
    {
        return rows.EnumerateArray().ToDictionary(row => Text(row, key), static row => row.Clone(), StringComparer.Ordinal);
    }

    private static JsonElement ReadJson(params string[] path)
    {
        return ReadJsonFile(RepositoryPaths.FromRepositoryRoot(path));
    }

    private static JsonElement ReadCanonicalManifest()
    {
        return ReadJsonFile(RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root, "manifest.json"));
    }

    private static JsonElement ReadJsonFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        return document.RootElement.Clone();
    }

    private static string Text(JsonElement value, string property)
    {
        return value.GetProperty(property).GetString() ?? throw new InvalidDataException($"Missing text: {property}");
    }

    private enum NotRunReason
    {
        InputsUnavailable, InputIdentityMismatch, UnsupportedRecipe, HostPreparationFailed,
        IcSelectionFailed, IcCompileFailed, ExecutionFailed, NoRecipeSelection, FixtureFailure,
    }

    private sealed record NotRunPin(string RouteId, NotRunReason Reason);
    private sealed record ByteResult(string Status, NotRunReason? Reason, string Detail);
    private sealed class OutputBytesUnavailableException(NotRunReason reason, string message) : Exception(message)
    {
        internal NotRunReason Reason => reason;
    }
}
