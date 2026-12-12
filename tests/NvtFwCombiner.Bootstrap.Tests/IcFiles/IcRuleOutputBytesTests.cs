// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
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
    // These two routes must run whenever the private cases are configured.
    private static readonly ImmutableArray<NotRunPin> RepositoryOnlyPins =
    [
        new("route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-42-nt51925-ctrlram-fw200-cascade-tp-work-192k", NotRunReason.InputsUnavailable),
    ];

    private static readonly ImmutableArray<NotRunPin> NotRunPins =
    [
        .. RepositoryPaths.IsTestDataRootConfigured ? [] : RepositoryOnlyPins,
        new("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-41-nt51925-ctrlram-fw141-single-tp-work-192k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-41-nt51925-ctrlram-fw200-single-tp-work-192k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-44-nt51925-ctrlram-fw141-single-full-flash-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-4-1-ic-44-nt51925-ctrlram-fw200-single-full-flash-256k", NotRunReason.InputsUnavailable),
        new("route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-42-nt51925-ctrlram-fw141-cascade-tp-work-192k", NotRunReason.InputsUnavailable),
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
        Assert.Equal(94, policyIds.Length);
        Assert.Equal(policyIds, captures.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(policyIds, declarations.Keys.Order(StringComparer.Ordinal));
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
                CanonicalCapabilityPolicyRoute policy = products.Policy.Routes.First(row => row.Identity.RouteId == route.RouteId);
                Assert.Equal(policy.CapabilityFingerprint, Text(recipe, "capabilityFingerprint"));
                result = await MeasureRouteAsync(route, policy.Identity.WorkflowId, recipe, captures[route.RouteId], workspace);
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
            else if (result.Status != ExpectedStatus(route.RouteId))
            {
                failures.Add(line);
            }
        }

        output.WriteLine(products.DescribeCompilationCounts());
        Assert.Equal(NotRunPins.OrderBy(static pin => pin.RouteId, StringComparer.Ordinal),
            observedPins.OrderBy(static pin => pin.RouteId, StringComparer.Ordinal));
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // At 81fcebd3f, ADR 0089 refuses these four conflicting DP/TP recipes.
    // The other measured routes must match g.0 even if both live plans agree.
    private static bool ExpectsRefusal(string routeId)
    {
        return routeId is
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k" or
            "route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k" or
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k" or
            "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k";
    }

    // The owner cases have no g.0 capture. MeasureRouteAsync has already checked
    // their output against the owner output, so they must equal the live product.
    private static string ExpectedStatus(string routeId)
    {
        return ExpectsRefusal(routeId) ? "EXPECTED-REFUSAL"
            : RepositoryOnlyPins.Any(pin => pin.RouteId == routeId) ? "PRODUCT-EQUAL"
            : "BYTES-EQUAL";
    }

    private async Task<ByteResult> MeasureRouteAsync(
        IcRuleInventoryRoute route, string workflow, JsonElement recipe, JsonElement capture, TempWorkspace workspace)
    {
        PreparedInputs inputs;
        if (RepositoryPaths.IsTestDataRootConfigured && recipe.TryGetProperty("mirrorCaseId", out JsonElement caseId))
        {
            JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
                workflow, caseId.GetString()!, Nt51925CanonicalGoldenTests.CaseRoot);
            inputs = new PreparedInputs(Nt51925CanonicalGoldenTests.CopyInputs(workspace, goldenCase), [], goldenCase);
        }
        else
        {
            inputs = await PrepareInputsAsync(route, recipe, capture, workspace);
        }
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
                if (ExpectsRefusal(route.RouteId))
                {
                    CompositionExecutionResult refused = await ExecuteResultAsync(product, candidate.Plan);
                    Assert.Equal(CompositionExecutionStatus.Failed, refused.Status);
                    Assert.Empty(refused.OutputBytes.ToArray());
                    Assert.Empty(refused.Mutations);
                    CompositionIssue issue = Assert.Single(refused.Issues);
                    Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, issue.Code);
                    Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
                    Assert.Equal("overlay-selected-inputs", issue.OperationId);
                    ExclusiveMergeOverlapDiagnostic conflict = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(issue.ExclusiveMergeOverlap);
                    Assert.Equal("output-image", conflict.TargetSpaceId);
                    Assert.Equal(1441, conflict.TotalRangeCount);
                    Assert.Equal(256, conflict.Ranges.Count);
                    Assert.True(conflict.IsTruncated);
                    Assert.Equal(ByteRange.FromStartEndExclusive(0xA000, 0xA036), conflict.Ranges[0].Range);
                    Assert.All(conflict.Ranges, static range => Assert.Equal(["dp-input", "tp-input"], range.SlotIds));
                    measured.Add(new ByteResult("EXPECTED-REFUSAL", null, issue.Code));
                    output.WriteLine($"selection | {route.RouteId} | {seed.Binding} | EXPECTED-REFUSAL | {issue.Code}; target={conflict.TargetSpaceId}; ranges={conflict.Ranges.Count}/{conflict.TotalRangeCount}; output.length=0");
                    continue;
                }
                byte[] actual = await ExecuteAsync(product, candidate.Plan);
                if (inputs.MirrorCase is { } ownerCase)
                {
                    Nt51925CanonicalGoldenTests.AssertOwnerOutput(ownerCase, actual);
                }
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
                : new ByteResult(measured.All(static result => result.Status == "EXPECTED-REFUSAL") ? "EXPECTED-REFUSAL"
                    : measured.All(static result => result.Status == "BYTES-EQUAL") ? "BYTES-EQUAL" : "PRODUCT-EQUAL",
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
