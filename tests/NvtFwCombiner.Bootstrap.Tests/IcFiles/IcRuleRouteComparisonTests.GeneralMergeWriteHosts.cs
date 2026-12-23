// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Replays the existing header and final-byte request through the IC public Customized Merge host.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private async Task AssertGeneralMergeWriteHostsEqualAsync(BuiltInGeneralMergeContractRequest request,
        byte[] source, ReadOnlyMemory<byte> expectedBytes, JsonObject stored)
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-merge-header-writes");
        string sourcePath = workspace.Write("source.bin", source);
        GeneralMergeDraftState draft = new(request.Initializer, new GeneralMappingDraftState(
            [.. request.Mappings.Select(mapping => new GeneralMappingDraftRow(mapping.MappingId,
                mapping.OperationKind, GeneralMappingSource.File(sourcePath), mapping.SourceRange,
                mapping.TargetSpaceId, mapping.TargetRange, mapping.OverlapPolicy, mapping.Alignment,
                mapping.Reason, mapping.TargetRegionId, mapping.Provenance))]));
        CompositionHostServices current = await CtrlRamHostAsync();
        GeneralAuthoringSessionPreparation actual = await PrepareGeneralMergeWriteHostAsync(current, request.IcId, draft);
        ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.AcceptedSession);
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(actual.Readiness);
        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await current.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(actualSession, new RunDestination.Preview(), actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        string directory = workspace.PathFor("ic");
        _ = Directory.CreateDirectory(directory);
        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await current.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(actualSession, new RunDestination.Loose(new OutputTarget.Automatic(directory)), actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        ResolvedCapability publication = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
        IcStoredGeneralMergeDeliveryExpectations.AssertRun(stored["preview"]!.AsObject(), preview, publication);
        IcStoredGeneralMergeDeliveryExpectations.AssertRun(stored["build"]!.AsObject(), build, publication);

        Assert.Equal(expectedBytes.ToArray(), preview.OutputBytes.ToArray());
        Assert.Equal(expectedBytes.ToArray(), build.OutputBytes.ToArray());
        Assert.Equal(expectedBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(Path.Combine(directory, build.OutputFileName)));
        CompositionRunResult[] runs = [preview, build];
        Assert.All(runs, static run =>
        {
            Assert.Equal(4, run.Report.Mutations.Count);
            Assert.Equal(4, run.Report.Operations.Count);
            Assert.All(run.Report.Operations, static operation =>
            {
                Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind);
                Assert.Empty(operation.ExecutedCommands);
            });
        });
        Assert.Equal(source, IcRuleGoldenExecutionTests.ReadPath(sourcePath));
    }

    private static async Task<GeneralAuthoringSessionPreparation> PrepareGeneralMergeWriteHostAsync(
        CompositionHostServices host, string ic, GeneralMergeDraftState draft)
    {
        GeneralAuthoringSessionPreparation prepared = await host.GeneralAuthoring.PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge), ic, draft, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompiledComposition compiled = Assert.IsType<ResolvedCapability>(session.ExactCapability).CompiledComposition;
        Assert.Empty(compiled.V2Details.Provenance.ValidationRequirements);
        Assert.Equal(4, compiled.Plan.OrderedOperations.Count);
        Assert.All(compiled.Plan.OrderedOperations,
            static operation => Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind));
        return prepared;
    }
}
