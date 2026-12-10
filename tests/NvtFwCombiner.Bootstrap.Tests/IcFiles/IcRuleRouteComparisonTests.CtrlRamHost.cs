// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Runs CtrlRAM through the public host authoring, readiness and execution entry points.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group01
    {
        /// <summary>Both sources must build identical complete outputs from exact full-flash and TP-work references.</summary>
        [Theory]
        [InlineData("NT51923", "single", "nt51923-fw141-single-auto-prj-662-20260717", 0x40000)]
        [InlineData("NT51923", "single", "nt51923-fw141-single-auto-prj-662-20260717", 0x3C000)]
        [InlineData("NT51923", "cascade", "nt51923-fw141-cascade3-auto-prj-734-20260717", 0x40000)]
        [InlineData("NT51923", "cascade", "nt51923-fw141-cascade3-auto-prj-734-20260717", 0x3C000)]
        [InlineData("NT51926", "single", "nt51926-fw200-single-auto-prj-597-20260718", 0x40000)]
        [InlineData("NT51926", "single", "nt51926-fw200-single-auto-prj-597-20260718", 0x3C000)]
        [InlineData("NT51926", "cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", 0x40000)]
        [InlineData("NT51926", "cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", 0x3C000)]
        [InlineData("NT51929", "single", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000)]
        [InlineData("NT51932", "cascade_2to8", "nt51932-fw200-cascade3-auto-prj-525-20260718", 0x40000)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x40000)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x37000)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x80000)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x37000)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x80000)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x37000)]
        public async Task CtrlRamPublicHostBuildsMatchV2(string ic, string number, string caseId, int referenceLength)
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-source-host");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, referenceLength);

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, null, workspace);
        }

        /// <summary>V2-admitted longer references retain complete plan and output parity.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x40001)]
        [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", 0x80001)]
        public async Task CtrlRamPublicHostRuntimeEnvelopeMatchesV2(string ic, string caseId, int length)
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-envelope-host");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, length);
            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, "single", inputs, null, workspace);
        }
    }

    private Task<CompositionHostServices> CtrlRamHostAsync(bool useIc, bool syntheticAbFormat = false)
    {
        return products.GetOrCompile(syntheticAbFormat ? "ctrlram-public-host-synthetic-ab-format" : "ctrlram-public-host",
            useIc, () => CreateCtrlRamHostAsync(useIc, syntheticAbFormat));
    }

    // A synthetic host adds only the test-owned configurable AB format to both sources.
    private Task<CompositionHostServices> CreateCtrlRamHostAsync(bool useIc, bool syntheticAbFormat = false)
    {
        return BuiltInFirmwareComparisonTestSupport.CreateHostAsync(useIc, products.Policy, TestContext.Current.CancellationToken,
            syntheticAbFormat);
    }

    private static Dictionary<string, byte[]> CtrlRamHostInputs(string caseId, int referenceLength)
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace, caseId);
        JsonElement reference = Assert.Single(golden.GetProperty("artifacts").EnumerateArray(),
            static artifact => artifact.GetProperty("artifactId").GetString() == "expected-output");
        JsonElement[] normal = [.. golden.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("artifactId").GetString() == "normal-ctrlram-input")];
        byte[] original = IcMetadataComparisonFixture.ReadArtifact(reference, caseId);
        byte[] bytes = new byte[referenceLength];
        original.AsSpan(0, Math.Min(original.Length, referenceLength)).CopyTo(bytes);
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = bytes,
        };
        if (normal.Length != 0)
        {
            inputs.Add("replace-ctrlram-normal", IcMetadataComparisonFixture.ReadArtifact(Assert.Single(normal), caseId));
        }
        else
        {
            foreach ((string slot, string path) in IcRuleGoldenExecutionTests.ReplacementPaths(golden))
            {
                inputs.Add(slot, IcRuleGoldenExecutionTests.ReadPath(path));
            }
        }
        return inputs;
    }

    private async Task AssertCtrlRamHostRunsEqualAsync(string ic, string number, Dictionary<string, byte[]> inputs,
        CtrlRamAuthoringDraftState? draft, TempWorkspace workspace)
    {
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        Dictionary<string, string> hashes = inputs.ToDictionary(static pair => pair.Key,
            static pair => IcRuleComparisonProducts.HashBytes(pair.Value), StringComparer.Ordinal);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, ic, number, paths, inputs, draft);
        CompositionRunResult expectedPreview = await ExecuteCtrlRamHostAsync(v2, expected, ic, number, paths, false, workspace.PathFor("preview.bin"));
        CompositionRunResult expectedBuild = await ExecuteCtrlRamHostAsync(v2, expected, ic, number, paths, true, workspace.PathFor("v2/result.bin"));
        ActiveSessionSnapshot actual;
        CompositionRunResult actualPreview;
        CompositionRunResult? actualBuild = null;
        try
        {
            actual = PrepareCtrlRamHost(current, ic, number, paths, inputs, draft);
            actualPreview = await ExecuteCtrlRamHostAsync(current, actual, ic, number, paths, false, workspace.PathFor("preview.bin"));
            actualBuild = await ExecuteCtrlRamHostAsync(current, actual, ic, number, paths, true, workspace.PathFor("ic/result.bin"));
        }
        finally
        {
            DumpCtrlRamHostComparison(ic, inputs[CompositionSlotIds.ReplaceBase], draft, expected, expectedBuild, actualBuild);
        }
        ResolvedCapability expectedCapability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
        ResolvedCapability actualCapability = Assert.IsType<ResolvedCapability>(actual.ExactCapability);
        Assert.Equal(expectedCapability.CapabilityFingerprint, expectedCapability.CompiledComposition.CapabilityFingerprint);
        Assert.Equal(actualCapability.CapabilityFingerprint, actualCapability.CompiledComposition.CapabilityFingerprint);
        Assert.Equal(expectedCapability.CompiledComposition.Eligibility, actualCapability.CompiledComposition.Eligibility);
        // Publication binding is checked above. The existing complete comparison consumes unbound compiler products.
        List<PlanDifference> differences = CompositionDifferences(
            CompiledComposition.CreateV2(expectedCapability.CompiledComposition.Plan, expectedCapability.CompiledComposition.V2Details),
            CompiledComposition.CreateV2(actualCapability.CompiledComposition.Plan, actualCapability.CompiledComposition.V2Details));
        Assert.True(MatchesExpectedDifferences(actualCapability.Identity.RouteId, [.. differences]),
            actualCapability.Identity.RouteId + " | " + string.Join("; ", differences));

        AssertCtrlRamHostOutputsEqual(expectedPreview, actualPreview);
        AssertCtrlRamHostOutputsEqual(expectedBuild, actualBuild);
        Assert.Equal(actualPreview.OutputBytes.ToArray(), actualBuild.OutputBytes.ToArray());
        AssertCtrlRamHostBanksPreserved(inputs[CompositionSlotIds.ReplaceBase], draft, expectedCapability,
            [expectedPreview, actualPreview, expectedBuild, actualBuild]);
        AssertCtrlRamVersionWriteAudit(inputs[CompositionSlotIds.ReplaceBase], actualCapability,
            [expectedPreview, actualPreview, expectedBuild, actualBuild]);
        if (draft is CtrlRamFirmwareVersionDraftState version)
        {
            AssertStandardVersionRunFacts(expectedPreview, actualPreview, actualCapability.CompiledComposition, version);
            AssertStandardVersionRunFacts(expectedBuild, actualBuild, actualCapability.CompiledComposition, version);
        }
        else
        {
            AssertCtrlRamHostReportFactsEqual(expectedPreview.Report, actualPreview.Report);
            AssertCtrlRamHostReportFactsEqual(expectedBuild.Report, actualBuild.Report);
        }
        AssertReportProjectionEqual(JsonNode.Parse(CompositionRunReportJson.Serialize(expectedPreview))!.AsObject(),
            JsonNode.Parse(CompositionRunReportJson.Serialize(actualPreview))!.AsObject(),
            Assert.IsType<ResolvedCapability>(expectedPreview.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualPreview.ResolvedCapability), expectedPreview.OutputBytes.ToArray());
        AssertReportProjectionEqual(JsonNode.Parse(CompositionRunReportJson.Serialize(expectedBuild))!.AsObject(),
            JsonNode.Parse(CompositionRunReportJson.Serialize(actualBuild))!.AsObject(),
            Assert.IsType<ResolvedCapability>(expectedBuild.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualBuild.ResolvedCapability), expectedBuild.OutputBytes.ToArray());
        Assert.All(inputs, pair => Assert.Equal(hashes[pair.Key], IcRuleComparisonProducts.HashBytes(pair.Value)));
        Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
    }

    private static ActiveSessionSnapshot PrepareCtrlRamHost(CompositionHostServices host, string ic, string number,
        Dictionary<string, string> paths, Dictionary<string, byte[]> inputs, CtrlRamAuthoringDraftState? draft,
        AuthoringSessionState? session = null)
    {
        CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
            session ?? new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs, draft);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        Assert.DoesNotContain(prepared.Issues, static issue => issue.Code == CanonicalCapabilityCompilationContract.SourceMismatchIssueCode);
        return Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
    }

    private static async Task<CompositionRunResult> ExecuteCtrlRamHostAsync(CompositionHostServices host,
        ActiveSessionSnapshot session, string ic, string number, Dictionary<string, string> paths, bool build, string outputPath)
    {
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await host.CtrlRamAuthoring.GetActionReadinessAsync(ic, number, paths, session, TestContext.Current.CancellationToken));
        Assert.Empty(readiness.Preview.Blockers);
        Assert.Empty(readiness.Build.Blockers);
        // A locked output name (NT51925) rejects an explicit path, so that build names the file inside the same directory.
        bool lockedName = !Assert.IsType<ResolvedCapability>(session.ExactCapability)
            .CompiledComposition.V2Details.OutputNamingRequirement.AllowOverride;
        string directory = Path.GetDirectoryName(outputPath)!;
        if (build && lockedName)
        {
            _ = Directory.CreateDirectory(directory);
        }
        return await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, paths, build,
            outputPath: build && !lockedName ? outputPath : null,
            automaticOutputDirectory: build && lockedName ? directory : null,
            actionReadiness: readiness), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
    }

    private static void AssertCtrlRamHostOutputsEqual(CompositionRunResult expected, CompositionRunResult actual)
    {
        string detail = $"V2 status: {expected.Status}; IC status: {actual.Status}; " +
            $"V2 issue codes: [{string.Join(", ", expected.Report.Issues.Select(static issue => issue.Code))}]; " +
            $"IC issue codes: [{string.Join(", ", actual.Report.Issues.Select(static issue => issue.Code))}]";
        TestContext.Current.TestOutputHelper!.WriteLine(detail);
        Assert.True(expected.Status == CompositionExecutionStatus.Succeeded, detail);
        Assert.True(expected.Status == actual.Status, detail);
        Assert.Equal(expected.OutputBytes.ToArray(), actual.OutputBytes.ToArray());
        Assert.Equal(expected.OutputFileName, actual.OutputFileName);
        Assert.Equal(expected.OutputSha256, actual.OutputSha256);
        Assert.Equal(expected.OutcomeStatus, actual.OutcomeStatus);
        if (actual.Report.ExperienceId == ExperienceIds.StandardMerge && actual.Report.IcId is "NT51950" or "NT51951")
        {
            JsonObject before = DeliveredReportComparison.NormalizeDeliveredReport(
                JsonNode.Parse(CompositionRunReportJson.Serialize(expected))!.AsObject(),
                Assert.IsType<ResolvedCapability>(expected.ResolvedCapability));
            JsonObject after = DeliveredReportComparison.NormalizeDeliveredReport(
                JsonNode.Parse(CompositionRunReportJson.Serialize(actual))!.AsObject(),
                Assert.IsType<ResolvedCapability>(actual.ResolvedCapability));
            DeliveredReportComparison.ApplyStandardOverlayReport(before, expected.OutputBytes.ToArray());
            DeliveredReportComparison.AssertEqual(before, after, "Report");
            return;
        }
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.Mutations, actual.Report.Mutations, "Mutations"));
        Assert.All(actual.Report.Operations.Where(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor),
            static operation => Assert.NotEmpty(operation.ExecutedCommands));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.Validations, actual.Report.Validations, "Validations"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.ImageInitialization, actual.Report.ImageInitialization, "Initializer"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.SourceEnvelope, actual.Report.SourceEnvelope, "SourceEnvelope"));
        Assert.Equal(expected.Report.Issues.Select(static issue => (issue.Code, issue.Severity)),
            actual.Report.Issues.Select(static issue => (issue.Code, issue.Severity)));
    }
}
