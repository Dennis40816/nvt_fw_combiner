// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks native AB reports against declared plans and the existing V2 processor output.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private async Task AssertNativeAbFormatRunAsync(CompositionRunResult baseline, CompositionRunResult actual,
        Dictionary<string, byte[]> inputs)
    {
        Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
        Assert.Equal(baseline.Status, actual.Status);
        ResolvedCapability expectedPublication = Assert.IsType<ResolvedCapability>(baseline.ResolvedCapability);
        ResolvedCapability actualPublication = Assert.IsType<ResolvedCapability>(actual.ResolvedCapability);
        CompiledComposition composition = actualPublication.CompiledComposition;
        AssertCapturedNativeAbPlan(expectedPublication.CompiledComposition, composition);
        AssertNativeAbBytes(baseline.OutputBytes, actual.OutputBytes);
        Assert.Equal(composition.Plan.OutputInitialization.Capacity, actual.OutputBytes.Length);
        Assert.Equal(baseline.OutputFileName, actual.OutputFileName);
        Assert.Equal(baseline.OutcomeStatus, actual.OutcomeStatus);

        // Replay only the V2 combiner's three imported fields. Every host step,
        // mutation hash and native output byte is executed by the shared engine.
        CompositionExecutionResult oracle = await CompositionEngine.ExecuteAsync(composition.Plan,
            new CompositionExecutionInput(inputs), (_, buffer, _, _, _) =>
            {
                byte[] processed = buffer.ToArray();
                foreach (CompositionOperation writeback in composition.Plan.OrderedOperations.Where(static operation =>
                    operation.OperationId.StartsWith("import-postbuild-b-", StringComparison.Ordinal)))
                {
                    baseline.OutputBytes.Span.Slice(checked((int)writeback.TargetRange.Start), checked((int)writeback.TargetRange.Length))
                        .CopyTo(processed.AsSpan(checked((int)writeback.SourceRange!.Value.Start)));
                }
                return ValueTask.FromResult(CompositionExternalProcessorResult.Success(processed));
            }, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, oracle.Status);
        Assert.Equal(oracle.OutputBytes.ToArray(), actual.OutputBytes.ToArray());
        MutationRunSummary[] mutations = [.. oracle.Mutations.Select(CompositionRunReport.ToMutationSummary)];
        Assert.Null(IcContractStructuralComparer.FirstDifference(mutations, actual.Report.Mutations, "Mutations"));
        Assert.Equal(composition.Plan.OrderedOperations.Count, actual.Report.Operations.Count);
        foreach ((CompositionOperation declared, OperationRunSummary reported) in composition.Plan.OrderedOperations.Zip(actual.Report.Operations))
        {
            IReadOnlyList<ExternalProcessInvocation> commands = declared.Kind == CompositionOperationKind.RunExternalProcessor
                ? reported.ExecutedCommands : [];
            OperationRunSummary expected = OperationRunSummary.FromDeclaration(declared, OperationRunStatus.Succeeded,
                commands, oracle.Issues);
            Assert.Null(IcContractStructuralComparer.FirstDifference(expected, reported, "Operation"));
        }
        Assert.NotEmpty(Assert.Single(actual.Report.Operations, static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor).ExecutedCommands);

        JsonObject left = DeliveredReportComparison.NormalizeDeliveredReport(
            JsonNode.Parse(CompositionRunReportJson.Serialize(baseline))!.AsObject(), expectedPublication);
        JsonObject right = DeliveredReportComparison.NormalizeDeliveredReport(
            JsonNode.Parse(CompositionRunReportJson.Serialize(actual))!.AsObject(), actualPublication);
        JsonNode oldProcessor = Assert.Single(left["Operations"]!.AsArray(), static operation =>
            operation!["Kind"]!.GetValue<string>() == "RunExternalProcessor")!;
        JsonNode newProcessor = Assert.Single(right["Operations"]!.AsArray(), static operation =>
            operation!["Kind"]!.GetValue<string>() == "RunExternalProcessor")!;
        DeliveredReportComparison.AssertEqual(oldProcessor["ExecutedCommands"], newProcessor["ExecutedCommands"], "Commands");
        // These complete sections were verified above from the declaration and
        // replay, so the remaining report must retain every other V2 value.
        left["Operations"] = right["Operations"]!.DeepClone();
        left["Mutations"] = right["Mutations"]!.DeepClone();
        left["Output"]!["Size"] = oracle.OutputBytes.Length;
        left["Output"]!["Sha256"] = CanonicalSha256.Compute(oracle.OutputBytes.Span);
        left["AbMergeFormat"] = ExpectedAbFormatSummary(left["AbMergeFormat"]!.AsObject(), right["AbMergeFormat"]!.AsObject());
        AssertNativeAbIntermediateReceipt(baseline, actual, actualPublication, inputs, left);
        DeliveredReportComparison.AssertEqual(left, right, "Report");
    }

    private void AssertNativeAbIntermediateReceipt(CompositionRunResult baseline, CompositionRunResult actual,
        ResolvedCapability publication, Dictionary<string, byte[]> inputs, JsonObject expectedReport)
    {
        if (baseline.Report.BundleDelivery is not { } before)
        {
            return;
        }
        CompositionOutputBundleDeliverySummary after = Assert.IsType<CompositionOutputBundleDeliverySummary>(actual.Report.BundleDelivery);
        CompositionOutputBundleDeliveredArtifactSummary[] intermediates = [.. before.Artifacts.Where(static artifact => artifact.Role == "intermediate")];
        foreach (CompositionOutputBundleDeliveredArtifactSummary previous in intermediates)
        {
            Assert.Equal("ab-dummy-dp", previous.BindingId);
            CompositionOutputBundleDeliveredArtifactSummary delivered = Assert.Single(after.Artifacts,
                static artifact => artifact.Role == "intermediate" && artifact.BindingId == "ab-dummy-dp");
            byte[] oldBytes = IcRuleGoldenExecutionTests.ReadPath(Path.Combine(before.ResolvedDirectory, previous.DeliveredFileName));
            byte[] newBytes = IcRuleGoldenExecutionTests.ReadPath(Path.Combine(after.ResolvedDirectory, delivered.DeliveredFileName));
            AssertNativeAbBytes(oldBytes, newBytes);
            Assert.Equal(previous.Size, oldBytes.Length);
            Assert.Equal(previous.Sha256, CanonicalSha256.Compute(oldBytes));
            Assert.Equal(delivered.Size, newBytes.Length);
            Assert.Equal(delivered.Sha256, CanonicalSha256.Compute(newBytes));
            IPhysicalCompilationContext physical = publication.CompiledComposition.V2Details.Provenance.PhysicalContext;
            FirmwareArtifactPayload[] captures = [.. inputs.Where(static pair => pair.Key != "dp-ab-input")
                .Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
            CanonicalCompiledRoute dummy = new IcBuiltInFirmwareRouteCompilation(products.DynamicSource).CompileMapBoundPublication(
                publication.Identity, physical.CapacityBytes, captures, ["tp-a-input", "tp-b-input"], null,
                physical.TopologySelection).Require();
            Assert.Equal(dummy.Composition.Plan.OutputInitialization.Capacity, newBytes.Length);
            JsonNode receipt = Assert.Single(expectedReport["BundleDelivery"]!["Artifacts"]!.AsArray(), static artifact =>
                artifact!["Role"]!.GetValue<string>() == "intermediate" && artifact["BindingId"]!.GetValue<string>() == "ab-dummy-dp")!;
            receipt["Size"] = newBytes.Length;
            receipt["Sha256"] = CanonicalSha256.Compute(newBytes);
        }
    }
}
