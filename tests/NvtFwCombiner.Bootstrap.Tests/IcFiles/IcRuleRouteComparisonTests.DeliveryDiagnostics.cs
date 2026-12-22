// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the exact diagnostics retained by complete delivery comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {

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
