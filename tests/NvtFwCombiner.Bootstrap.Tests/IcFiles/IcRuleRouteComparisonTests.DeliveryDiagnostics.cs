// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the exact diagnostics retained by complete delivery comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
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
        string[] options = RemainingDeliveryArguments(workspace, ExperienceIds.CtrlRamReplace, "NT51929");
        string reportPath = workspace.PathFor("report.json");
        CompositionHostServices host = await CtrlRamHostAsync(false);
        CliRunResult result = await CliTestHarness.RunReplaceAsync(host,
            ["build", .. options, "--bundle-parent", workspace.Root, "--report", reportPath],
            TestContext.Current.CancellationToken);
        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        JsonObject report = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
        AssertDeliveryDiagnostics(report, result.Error);

        report["Issues"]![0]![field] = "changed";

        _ = Assert.ThrowsAny<XunitException>(() => AssertDeliveryDiagnostics(report, result.Error));
    }

    private static void AssertDeliveryDiagnostics(JsonObject report, string error)
    {
        // These retained owner fixtures deliberately supply a 655360-byte normal CtrlRAM source.
        string? message = report["ExperienceId"]!.GetValue<string>() == ExperienceIds.CtrlRamReplace
            ? report["IcId"]!.GetValue<string>() switch
            {
                "NT51929" => "Input bytes for address space 'replace-ctrlram-normal' exceed declared length and were truncated from 655360 to 18944 bytes; 636416 trailing bytes were discarded.",
                "NT51950" => "Input bytes for address space 'replace-ctrlram-normal' exceed declared length and were truncated from 655360 to 23552 bytes; 631808 trailing bytes were discarded.",
                _ => null,
            }
            : null;
        if (message is null)
        {
            Assert.Empty(error);
            Assert.Empty(report["Issues"]!.AsArray());
            return;
        }

        JsonObject expectedIssue = new()
        {
            ["Code"] = CompositionIssueCodes.InputAddressSpaceTruncated,
            ["Message"] = message,
            ["OperationId"] = "replace-ctrlram-normal",
            ["Severity"] = CompositionIssueSeverity.Warning,
        };
        JsonNode? actualIssue = Assert.Single(report["Issues"]!.AsArray());
        Assert.True(JsonNode.DeepEquals(expectedIssue, actualIssue), $"Expected issue: {expectedIssue}; actual: {actualIssue}");
        Assert.Equal($"Issues:{Environment.NewLine}  {CompositionIssueCodes.InputAddressSpaceTruncated} [replace-ctrlram-normal]: {message}{Environment.NewLine}",
            error);
    }
}
