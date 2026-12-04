// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReportReloadParityTests
{
    private static Dictionary<string, string> WriteInputs(TempWorkspace workspace, string workflow, string caseId,
        string? referenceArtifactId, string? normalArtifactId)
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase(workflow, caseId);
        Dictionary<string, string> artifacts = workflow == ExperienceIds.CtrlRamReplace
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = referenceArtifactId!,
                ["replace-ctrlram-normal"] = normalArtifactId!,
            }
            : golden.GetProperty("artifacts").EnumerateArray()
                .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
                .ToDictionary(static artifact => artifact.GetProperty("artifactId").GetString()!,
                    static artifact => artifact.GetProperty("artifactId").GetString()!, StringComparer.Ordinal);
        return artifacts.ToDictionary(static pair => pair.Key, pair => workspace.Write("inputs/" + pair.Key + ".bin",
            File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(golden, pair.Value), caseId))),
            StringComparer.Ordinal);
    }

    private static async Task<CompositionRunResult> BuildReportAsync(CompositionHostServices host,
        string workflow, string ic, Dictionary<string, string> paths, string outputPath)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        Dictionary<string, byte[]> bytes = paths.ToDictionary(static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value), StringComparer.Ordinal);
        ActiveSessionSnapshot accepted;
        CapabilityActionReadinessSnapshot? readiness = null;
        if (workflow == ExperienceIds.CtrlRamReplace)
        {
            CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(workflow), ic, IcNumberSelectionTokens.SingleChip, paths, bytes);
            Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
            accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
            readiness = await host.CtrlRamAuthoring.GetActionReadinessAsync(
                ic, IcNumberSelectionTokens.SingleChip, paths, accepted, TestContext.Current.CancellationToken);
        }
        else
        {
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompiledAuthoringSessionPreparation prepared = workflow == ExperienceIds.StandardMerge
                ? host.StandardMergeAuthoring.PrepareSession(new AuthoringSessionState(workflow), ic, inputs)
                : await host.AbMergeAuthoring.PrepareSessionAsync(new AuthoringSessionState(workflow), ic,
                    ic == "NT51950" ? IcNumberSelectionTokens.SingleChip : null, inputs, AbMergeDpMode.Normal,
                    TestContext.Current.CancellationToken);
            Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
            accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
            if (workflow == ExperienceIds.AbMerge)
            {
                readiness = await host.AbMergeAuthoring.GetActionReadinessAsync(accepted, TestContext.Current.CancellationToken);
            }
        }
        CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, paths, build: true, outputPath: outputPath, actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.True(result.Report.Output.Committed);
        Assert.Equal(result.OutputBytes.ToArray(), File.ReadAllBytes(outputPath));
        return result;
    }
}
