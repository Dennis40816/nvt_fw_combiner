// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static class IcStoredGeneralMergeDeliveryExpectations
{
    internal static void AssertReport(JsonObject expected, JsonObject report, ResolvedCapability publication)
    {
        StoredGeneralMergeExpectations.Equal(expected, "reportTopLevelKeys", report.Select(static pair => pair.Key).Order(StringComparer.Ordinal).ToArray());
        StoredGeneralMergeExpectations.Equal(expected, "report.Issues", report["Issues"]);
        StoredGeneralMergeExpectations.Equal(expected, "report.Output", report["Output"]);
        StoredGeneralMergeExpectations.Equal(expected, "report.Mutations", report["Mutations"]);
        StoredGeneralMergeExpectations.Equal(expected, "report.ImageInitialization", report["ImageInitialization"]);
        StoredGeneralMergeExpectations.Equal(expected, "normalizedReportSha256",
            StoredGeneralMergeExpectations.HashJson(DeliveredReportComparison.NormalizeDeliveredReport(report, publication)));
    }

    internal static void AssertRun(JsonObject expected, CompositionRunResult run, ResolvedCapability publication)
    {
        JsonObject report = JsonNode.Parse(CompositionRunReportJson.Serialize(run))!.AsObject();
        AssertReport(expected, report, publication);
        StoredGeneralMergeExpectations.Equal(expected, "status", run.Status.ToString());
        StoredGeneralMergeExpectations.Equal(expected, "outcomeStatus", run.OutcomeStatus);
        StoredGeneralMergeExpectations.Equal(expected, "outputFileName", run.OutputFileName);
        StoredGeneralMergeExpectations.Equal(expected, "outputSha256", CanonicalSha256.Compute(run.OutputBytes.Span));
        StoredGeneralMergeExpectations.Equal(expected, "outputLength", run.OutputBytes.Length);
        StoredGeneralMergeExpectations.Equal(expected, "issueCodes", run.Report.Issues.Select(static issue => issue.Code).ToArray());
        StoredGeneralMergeExpectations.Equal(expected, "mutationCount", run.Report.Mutations.Count);
        StoredGeneralMergeExpectations.Equal(expected, "operationCount", run.Report.Operations.Count);
    }

    internal static void AssertBundle(JsonObject expected, JsonObject report)
    {
        JsonObject receipt = report["BundleDelivery"]!.DeepClone().AsObject();
        string directory = receipt["ResolvedDirectory"]!.GetValue<string>();
        receipt["ResolvedDirectory"] = "<delivery>";
        StoredGeneralMergeExpectations.Equal(expected, "bundleDeliveryReceipt", receipt);
        Assert.Empty(Directory.EnumerateDirectories(directory));
        StoredGeneralMergeExpectations.Equal(expected, "deliveredFiles", Directory.EnumerateFiles(directory)
            .OrderBy(Path.GetFileName, StringComparer.Ordinal).Select(static path => new
            {
                name = Path.GetFileName(path),
                length = new FileInfo(path).Length,
                sha256 = CanonicalSha256.Compute(IcRuleGoldenExecutionTests.ReadPath(path)),
            }).ToArray());
        StoredGeneralMergeExpectations.Equal(expected, "firstOperationIds", report["Operations"]!.AsArray()
            .Select(static operation => operation!["OperationId"]!.GetValue<string>()).ToArray());
    }
}
