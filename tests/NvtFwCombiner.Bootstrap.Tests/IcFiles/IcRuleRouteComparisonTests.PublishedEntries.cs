// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses the public host and CLI comparison owners for retained route witnesses.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private CanonicalFormalRouteRuntimeCase PublishedFormalWitness(
        string routeId, int caseIndex, TempWorkspace workspace, CompositionHostServices host)
    {
        CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(
            CanonicalFormalRouteRuntimeFixtureCatalog.Create(), item => item.RouteId == routeId);
        CanonicalFormalRouteRuntimeCase witness =
            CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, host)[caseIndex];
        output.WriteLine($"{witness.CaseId} | runtime comparison, not Golden | " +
            string.Join("; ", witness.WitnessProvenance.Select(static item => $"{item.SlotId}: {item.Kind}")));
        return witness;
    }

    private static ActiveSessionSnapshot PublishedPreparedSession(CompiledAuthoringSessionPreparation prepared)
    {
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        return Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
    }

    private static void AssertPublishedSessionIdentity(
        string routeId, string mapId, ActiveSessionSnapshot expected, ActiveSessionSnapshot actual)
    {
        ResolvedCapability left = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
        ResolvedCapability right = Assert.IsType<ResolvedCapability>(actual.ExactCapability);
        Assert.Equal(routeId, left.Identity.RouteId);
        Assert.Equal(left.Identity, right.Identity);
        Assert.Equal(mapId, left.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
        // An IC compilation publishes its map identity through the physical context, as the catalog source reads it.
        Assert.Equal(mapId, Assert.IsType<IPhysicalCompilationContext>(
            right.CompiledComposition.V2Details.Provenance.Context, exactMatch: false).MapId);
    }

    private async Task AssertPublishedEntriesEqualAsync(
        CompositionHostServices v2, ActiveSessionSnapshot expectedSession,
        CompositionHostServices current, ActiveSessionSnapshot actualSession,
        Dictionary<string, string> paths, string[] options, TempWorkspace workspace,
        CapabilityActionReadinessSnapshot? expectedReadiness = null,
        CapabilityActionReadinessSnapshot? actualReadiness = null)
    {
        (CompositionRunResult preview, CompositionRunResult build) = await AssertMeasuredAcceptedRunsEqualAsync(
            v2, expectedSession, current, actualSession, paths, workspace, expectedReadiness, actualReadiness);
        string workflow = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability).Identity.WorkflowId;

        (CliRunResult expectedPreview, JsonObject expectedPreviewReport, ResolvedCapability expectedPreviewPublication) = await RunPublishedCliAsync(
            v2, workflow, options, workspace, "cli-v2", false);
        (CliRunResult actualPreview, JsonObject actualPreviewReport, ResolvedCapability actualPreviewPublication) = await RunPublishedCliAsync(
            current, workflow, options, workspace, "cli-ic", false);
        Assert.Equal(expectedPreview, actualPreview);
        AssertReportProjectionEqual(expectedPreviewReport, actualPreviewReport, expectedPreviewPublication, actualPreviewPublication);
        AssertPublishedCliOutputMatchesService(preview, actualPreviewReport);

        (CliRunResult expectedBuild, JsonObject expectedBuildReport, ResolvedCapability expectedBuildPublication) = await RunPublishedCliAsync(
            v2, workflow, options, workspace, "cli-v2", true);
        (CliRunResult actualBuild, JsonObject actualBuildReport, ResolvedCapability actualBuildPublication) = await RunPublishedCliAsync(
            current, workflow, options, workspace, "cli-ic", true);
        Assert.Equal(expectedBuild.Error, actualBuild.Error);
        AssertReportProjectionEqual(expectedBuildReport, actualBuildReport, expectedBuildPublication, actualBuildPublication);
        AssertDeliveredBundlesEqual(expectedBuildReport, actualBuildReport);
        AssertPublishedCliOutputMatchesService(build, actualBuildReport);
        string directory = actualBuildReport["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>();
        Assert.Equal(build.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(
            Path.Combine(directory, build.OutputFileName)));
    }

    private static async Task<(CliRunResult Run, JsonObject Report, ResolvedCapability Publication)> RunPublishedCliAsync(
        CompositionHostServices host, string workflow, string[] options,
        TempWorkspace workspace, string side, bool build)
    {
        string parent = workspace.PathFor(side);
        _ = Directory.CreateDirectory(parent);
        // Both sources print the same report path; read each projection before the next run replaces it.
        string reportPath = workspace.PathFor("cli-report.json");
        string[] delivery = build ? ["--bundle-parent", parent, "--bundle-name", "delivery"] : [];
        CliChoiceRecordingExecution execution = new(host.CompositionExecution);
        CliRunResult result = await CliTestHarness.RunAsync(host, workflow,
            [build ? "build" : "preview", .. options, .. delivery, "--report", reportPath],
            TestContext.Current.CancellationToken, execution);
        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        using FileStream stream = File.OpenRead(reportPath);
        return (result, Assert.IsType<JsonObject>(JsonNode.Parse(stream)),
            Assert.IsType<ResolvedCapability>(Assert.Single(execution.Requests).AcceptedSession.ExactCapability));
    }

    private static void AssertPublishedCliOutputMatchesService(CompositionRunResult service, JsonObject report)
    {
        Assert.Equal(service.OutputFileName, report["Output"]!["FileName"]!.GetValue<string>());
        Assert.Equal(service.OutputSize, report["Output"]!["Size"]!.GetValue<long>());
        Assert.Equal(service.OutputSha256, report["Output"]!["Sha256"]!.GetValue<string>());
        JsonObject serviceReport = Assert.IsType<JsonObject>(JsonNode.Parse(CompositionRunReportJson.Serialize(service)));
        DeliveredReportComparison.AssertEqual(serviceReport["Issues"], report["Issues"], "ServiceCli.Issues");
    }
}
