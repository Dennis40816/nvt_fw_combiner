// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Replays the existing header and final-byte request through both public General Merge hosts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private async Task AssertGeneralMergeWriteHostsEqualAsync(BuiltInGeneralMergeContractRequest request,
        byte[] source, ReadOnlyMemory<byte> expectedBytes)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-header-writes");
        string sourcePath = workspace.Write("source.bin", source);
        GeneralMergeDraftState draft = new(request.Initializer, new GeneralMappingDraftState(
            [.. request.Mappings.Select(mapping => new GeneralMappingDraftRow(mapping.MappingId,
                mapping.OperationKind, GeneralMappingSource.File(sourcePath), mapping.SourceRange,
                mapping.TargetSpaceId, mapping.TargetRange, mapping.OverlapPolicy, mapping.Alignment,
                mapping.Reason, mapping.TargetRegionId, mapping.Provenance))]));
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        GeneralAuthoringSessionPreparation expected = await PrepareGeneralMergeWriteHostAsync(v2, request.IcId, draft);
        GeneralAuthoringSessionPreparation actual = await PrepareGeneralMergeWriteHostAsync(current, request.IcId, draft);
        ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.AcceptedSession);
        ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.AcceptedSession);

        (CompositionRunResult preview, CompositionRunResult build) = await AssertMeasuredAcceptedRunsEqualAsync(
            v2, expectedSession, current, actualSession, new Dictionary<string, string>(StringComparer.Ordinal), workspace,
            Assert.IsType<CapabilityActionReadinessSnapshot>(expected.Readiness),
            Assert.IsType<CapabilityActionReadinessSnapshot>(actual.Readiness));

        Assert.Equal(expectedBytes.ToArray(), preview.OutputBytes.ToArray());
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
