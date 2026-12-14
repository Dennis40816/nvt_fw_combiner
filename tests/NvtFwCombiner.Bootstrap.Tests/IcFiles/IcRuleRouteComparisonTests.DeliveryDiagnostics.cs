// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the exact diagnostics retained by complete delivery comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Each warning field remains mandatory even when the delivery itself succeeds.</summary>
        [Theory]
        [InlineData("Code")]
        [InlineData("Message")]
        [InlineData("OperationId")]
        [InlineData("Severity")]
        public async Task DeliveryDiagnosticsRejectChangedTruncationWarningAsync(string field)
        {
            ArgumentNullException.ThrowIfNull(field);
            using TempWorkspace workspace = TempWorkspace.Create("delivery-diagnostics");
            string[] options = RemainingDeliveryArguments(workspace, ExperienceIds.CtrlRamReplace, "NT51929", "");
            string reportPath = workspace.PathFor("report.json");
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(false);
            CliRunResult result = await CliTestHarness.RunReplaceAsync(host,
                ["build", .. options, "--bundle-parent", workspace.Root, "--report", reportPath],
                TestContext.Current.CancellationToken);
            Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
            JsonObject report = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
            JsonObject expectedIssue = new()
            {
                ["Code"] = CompositionIssueCodes.InputAddressSpaceTruncated,
                ["Message"] = "Input bytes for address space 'replace-ctrlram-normal' exceed declared length and were truncated from 655360 to 18944 bytes; 636416 trailing bytes were discarded.",
                ["OperationId"] = "replace-ctrlram-normal",
                ["Severity"] = CompositionIssueSeverity.Warning,
            };
            Assert.True(JsonNode.DeepEquals(expectedIssue, Assert.Single(report["Issues"]!.AsArray())));
            await AssertDeliveryDiagnosticsAsync(report, result.Error);

            report["Issues"]![0]![field] = "changed";

            _ = await Assert.ThrowsAnyAsync<XunitException>(() => AssertDeliveryDiagnosticsAsync(report, result.Error));
        }
    }

    private static async Task AssertDeliveryDiagnosticsAsync(JsonObject report, string error)
    {
        // V2 owns the diagnostics for each actual input, not an IC-wide fixture size assumption.
        // AssertDeliveredBundlesEqual compares the complete issue objects between hosts.
        JsonArray issues = report["Issues"]!.AsArray();
        List<CompositionIssue> diagnostics = [];
        foreach (JsonNode? issue in issues)
        {
            JsonObject diagnostic = Assert.IsType<JsonObject>(issue);
            string severity = diagnostic["Severity"]!.GetValue<string>();
            Assert.True(severity is CompositionIssueSeverity.Info or CompositionIssueSeverity.Warning);
            diagnostics.Add(new CompositionIssue(diagnostic["Code"]!.GetValue<string>(),
                diagnostic["Message"]!.GetValue<string>(), diagnostic["OperationId"]?.GetValue<string>(), severity));
        }
        using StringWriter expected = new();
        if (diagnostics.Count > 0)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(expected, diagnostics);
        }
        Assert.Equal(expected.ToString(), error);
    }
}
