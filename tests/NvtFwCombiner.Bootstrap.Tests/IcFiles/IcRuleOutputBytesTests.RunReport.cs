using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcRuleOutputBytesTests
{
    // 2026-12-21: fixture identity pins include NT51951 AB and Standard LDC map custody.
    /// <summary>Compare real product reports and CLI output with the pre-refactor capture.</summary>
    [Theory]
    [InlineData("S23", "route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k")]
    [InlineData("AB29", "route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k")]
    [InlineData("R27", "route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k")]
    public async Task RunReportJsonG0(string name, string routeId)
    {
        using var workspace = TempWorkspace.Create("run-report-g0");
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), row => row.RouteId == routeId);
        JsonElement recipe = Index(ReadJson("docs", "references", "g0-output-baseline", "recipes.json")
            .GetProperty("recipes"), "routeId")[routeId];
        JsonElement capture = Index(ReadJson("docs", "references", "g0-output-baseline", "baseline.json")
            .GetProperty("routes"), "route_id")[routeId];
        PreparedInputs inputs = await PrepareInputsAsync(route, recipe, capture, workspace);
        CanonicalCapabilityPolicyRoute policy = Assert.Single(products.Policy.Routes, row => row.Identity.RouteId == routeId);
        PreparedProduct product = await PrepareSessionAsync(BootstrapTestHost.ProductServices, policy, route, recipe,
            BindPaths(route, recipe, inputs, policy.Identity.WorkflowId));
        JsonElement expected = ReadJson("tests", "NvtFwCombiner.Bootstrap.Tests", "IcFiles", "RunReportJsonG0.json");
        await CompareAsync("Preview");
        await CompareAsync("Build");
        if (name == "S23")
        {
            await CompareAsync("Refused");
            CliRunResult cli = await CliTestHarness.RunAsync(
                ["standard-merge", "preview", "--profile", "NT51923", "--dp", product.Paths["dp-input"],
                    "--tp", product.Paths["tp-input"], "--output", workspace.PathFor("g0.bin")],
                TestContext.Current.CancellationToken);
            JsonElement transcript = expected.GetProperty("cli");
            Assert.Equal(transcript.GetProperty("exitCode").GetInt32(), cli.ExitCode);
            Assert.Equal(Text(transcript, "stdout"), cli.Output);
            Assert.Equal(Text(transcript, "stderr"), cli.Error);
        }

        async Task CompareAsync(string action)
        {
            string runId = $"g0-{name}-{action}";
            bool refused = action == "Refused";
            CompositionRunExecutionMetricsTests.CountingOutputWriter? writer = action == "Preview" ? null : new();
            CompositionRunResult result = await ExecuteResultAsync(product, product.Composition.Plan, runId, writer, refused);
            if (refused)
            {
                Assert.Equal(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, Assert.Single(result.Report.Issues).Code);
            }
            else
            {
                RequireRunSucceeded(result);
            }
            Assert.Equal(action == "Build" ? 1 : 0, writer?.CallCount ?? 0);

            JsonElement frozen = expected.GetProperty(runId);
            string json = Text(frozen, "json");
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            Assert.Equal(frozen.GetProperty("length").GetInt32(), bytes.Length);
            Assert.Equal(Text(frozen, "sha256"), Hash(bytes));
            // Only the expected command locations vary with checkout and staging roots.
            if (name == "R27")
            {
                bytes = Encoding.UTF8.GetBytes(json
                    .Replace("{root}", EscapePath(RepositoryPaths.FindRepositoryRoot()), StringComparison.Ordinal)
                    .Replace("{temp}", EscapePath(Path.TrimEndingDirectorySeparator(Path.GetTempPath())), StringComparison.Ordinal));
            }
            byte[] actual = Encoding.UTF8.GetBytes(CompositionRunReportJson.Serialize(result));
            int offset = bytes.AsSpan().CommonPrefixLength(actual);
            Assert.True(offset == bytes.Length && offset == actual.Length, $"{runId}: first difference at byte {offset}.");
        }

        static string EscapePath(string path)
        {
            return JsonSerializer.Serialize(path)[1..^1];
        }
    }
}
