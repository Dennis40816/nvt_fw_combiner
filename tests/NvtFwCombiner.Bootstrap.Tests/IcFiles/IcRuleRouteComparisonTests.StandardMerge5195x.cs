// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains Standard Merge source envelopes and canonical naming through both public hosts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>DP-only nonstandard captures terminate with the same non-blocking warning before TP selection.</summary>
        [Theory]
        [InlineData("NT51950", 0x37000)]
        [InlineData("NT51950", 0x40001)]
        [InlineData("NT51950", 0x60000)]
        [InlineData("NT51950", 0x80001)]
        [InlineData("NT51950", 0x100001)]
        [InlineData("NT51951", 0x37000)]
        [InlineData("NT51951", 0x40001)]
        [InlineData("NT51951", 0x60000)]
        [InlineData("NT51951", 0x80001)]
        [InlineData("NT51951", 0x100001)]
        public async Task StandardMerge5195xDpOnlyWarningMatchesV2(string ic, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("standard-dp-only-parity");
            byte[] dp = new byte[length];
            string path = workspace.Write("dp.bin", dp);
            CompiledAuthoringSelectedInput[] inputs = [new CompiledAuthoringSelectedInput("dp-input", path, dp)];
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);
            CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);

            AssertStandard5195xPreparationEqual(expected, actual);
            AuthoringInputSlotStatus status = Assert.Single(Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot).InputSlotStatuses,
                static status => status.SlotId == "dp-input");
            Assert.Equal(AuthoringSlotLifecycle.Warning, status.InspectionLifecycle);
            Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", status.InspectionIssueCode);
            Assert.False(status.BlocksBuild);
            Assert.False(actual.Succeeded);
        }

        /// <summary>Canonical inputs and shorter/longer DP envelopes retain full bytes, issues, names and reports.</summary>
        [Theory]
        [InlineData("NT51950", "51950", 0x40000, "51950-dp-256k")]
        [InlineData("NT51950", "51950", 0x80000, "51950-dp-256k")]
        [InlineData("NT51950", "51950", 0x100000, "51950-dp-256k")]
        [InlineData("NT51950", "51950", 0x3FFFF, "51950-dp-256k")]
        [InlineData("NT51950", "51950", 0x60000, "51950-dp-256k")]
        [InlineData("NT51950", "51950", 0x100001, "51950-dp-256k")]
        [InlineData("NT51951", "51951", 0x40000, "51951-dp-512k")]
        [InlineData("NT51951", "51951", 0x80000, "51951-dp-512k")]
        [InlineData("NT51951", "51951", 0x100000, "51951-dp-512k")]
        [InlineData("NT51951", "51951", 0x3FFFF, "51951-dp-512k")]
        [InlineData("NT51951", "51951", 0x60000, "51951-dp-512k")]
        [InlineData("NT51951", "51951", 0x100001, "51951-dp-512k")]
        public async Task StandardMerge5195xPublicHostsKeepV2BytesWarningsAndName(string ic, string referenceIc, int length, string caseId)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            using TempWorkspace workspace = TempWorkspace.Create("standard-5195x-host-parity");
            JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc, caseId);
            Dictionary<string, byte[]> bytes = V2StandardMergeGoldenTestSupport.ReadInputs(golden.GetProperty("inputs"));
            byte[] original = bytes["dp-input"];
            byte[] dp = new byte[length];
            original.AsSpan(0, Math.Min(original.Length, length)).CopyTo(dp);
            bytes["dp-input"] = dp;
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);
            CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);

            Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            AssertStandard5195xPreparationEqual(expected, actual);
            ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
            ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
            ResolvedCapability left = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
            ResolvedCapability right = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
            NeutralPlanComparison.AssertStandardOverlayPlan(left.CompiledComposition.Plan, right.CompiledComposition.Plan);
            Assert.Equal(left.CompiledComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution,
                right.CompiledComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution);
            await AssertStandard5195xInspectionEqualAsync(ic, v2, current, paths, left, right);
            CompositionRunResult expectedRun = await v2.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(expectedSession, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
            CompositionRunResult actualRun = await current.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(actualSession, paths, false),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
            AssertCtrlRamHostOutputsEqual(expectedRun, actualRun);
            Assert.DoesNotContain('{', actualRun.OutputFileName);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedRun.Report.Issues, actualRun.Report.Issues, "Issues"));
            Comparison.AssertReportProjectionEqual(JsonNode.Parse(CompositionRunReportJson.Serialize(expectedRun))!.AsObject(),
                JsonNode.Parse(CompositionRunReportJson.Serialize(actualRun))!.AsObject(),
                Assert.IsType<ResolvedCapability>(expectedRun.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualRun.ResolvedCapability), expectedRun.OutputBytes.ToArray());
            Comparison.CapturedOutput.WriteLine($"{ic}: DP length 0x{length:X} (reference DP 0x{original.Length:X}); output 0x{actualRun.OutputBytes.Length:X}; " +
                $"V2 SHA256 {expectedRun.OutputSha256}; IC SHA256 {actualRun.OutputSha256}; {actualRun.OutputFileName}; " +
                "complete V2 output/report comparison; resized inputs are not Golden.");
        }

        /// <summary>A source envelope still requires its complete original template pin.</summary>
        [Theory]
        [InlineData("NT51950", true)]
        [InlineData("NT51950", false)]
        [InlineData("NT51951", true)]
        [InlineData("NT51951", false)]
        public void StandardMerge5195xEnvelopeRejectsMissingOrWrongTemplatePin(string ic, bool missing)
        {
            ArgumentNullException.ThrowIfNull(ic);
            string layout = ic.ToLowerInvariant() + "-standard-merge-256k";
            (IcRuleCatalog catalog, IcRuleSelection selection) = Comparison.EnvelopeSelection(ic, layout);
            CapabilityRouteIdentity identity = new(ic, ExperienceIds.StandardMerge, "selector-free", layout);
            IcPublishedRoute row = Assert.Single(catalog.PublishedRoutes, row => row.RouteId == identity.RouteId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections,
                static item => !item.Facts.ContainsKey("ldc-input")) with
            {
                V2PlanFingerprint = missing ? string.Empty : new string('0', 64),
            };
            IcPublishedRoute changed = row with { Publication = row.Publication with { Selections = [declaration] } };
            IcRuleCompileRequest request = new(
                [new IcResolvedInput("dp-input", "dp-input", 0x60000), new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);

            IcPublishedPlanAdmission admission = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(changed, declaration, catalog, selection, request)).Value.Admission;

            Assert.Null(admission.Binding);
            Assert.Equal(missing ? IcPublishedPlanRefusalKind.MissingFingerprint : IcPublishedPlanRefusalKind.FingerprintMismatch,
                Assert.IsType<IcPublishedPlanRefusal>(admission.Refusal).Kind);
        }

        /// <summary>The first DP byte below the required TP overlay remains refused through public hosts.</summary>
        [Theory]
        [InlineData("NT51950")]
        [InlineData("NT51951")]
        public async Task StandardMerge5195xShortEnvelopeKeepsV2Refusal(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("standard-short-envelope-parity");
            byte[] dp = new byte[0x36FFF];
            CompiledAuthoringSelectedInput[] inputs =
                [new CompiledAuthoringSelectedInput("dp-input", workspace.Write("dp.bin", dp), dp)];
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);
            CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic, inputs);

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.NotEmpty(expected.Issues);
            Assert.Equal(expected.SessionIssue, actual.SessionIssue);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Refusal.Issues"));
            Assert.Null(actual.Snapshot?.ExactCapability);
        }
    }

    private static async Task AssertStandard5195xInspectionEqualAsync(string ic, CompositionHostServices v2,
        CompositionHostServices current, Dictionary<string, string> paths, ResolvedCapability? left, ResolvedCapability? right)
    {
        FirmwareInspectionSnapshotInput[] expectedInputs = [.. paths.Select(pair => new FirmwareInspectionSnapshotInput(
            pair.Key, pair.Value, TpPath: pair.Key == "dp-input" ? paths["tp-input"] : null,
            StandardMergeAddressSpaceId: pair.Key, ExactCapability: left))];
        FirmwareInspectionSnapshotInput[] actualInputs = [.. expectedInputs.Select(input => input with { ExactCapability = right })];
        FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, expectedInputs, TestContext.Current.CancellationToken);
        FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            ic, actualInputs, TestContext.Current.CancellationToken);
        Assert.True(expected.IsContentStable);
        Assert.True(actual.IsContentStable);
        Assert.Equal(expected.FileStamps, actual.FileStamps);
        Assert.All(expected.InspectionsById, pair =>
        {
            FirmwareInspectionSnapshot baseline = pair.Value;
            FirmwareInspectionSnapshot candidate = actual.InspectionsById[pair.Key];
            Assert.Empty(IcContractStructuralComparer.AllDifferences(baseline.FirmwareConfig, candidate.FirmwareConfig, "FirmwareConfig"));
            Assert.Equal(baseline.DpVersion, candidate.DpVersion);
            Assert.Equal(baseline.CmiDpCode, candidate.CmiDpCode);
            Assert.Equal(baseline.DpMetadataPrerequisite, candidate.DpMetadataPrerequisite);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(baseline.AuthoringCompilationIssues,
                candidate.AuthoringCompilationIssues, "AuthoringCompilationIssues"));
            AuthoringInputSlotStatus expectedStatus = Assert.IsType<AuthoringInputSlotStatus>(baseline.InputSlotStatus);
            AuthoringInputSlotStatus actualStatus = Assert.IsType<AuthoringInputSlotStatus>(candidate.InputSlotStatus);
            Assert.False(expectedStatus.BlocksBuild);
            Assert.False(actualStatus.BlocksBuild);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedStatus.Inspection, actualStatus.Inspection, "Inspection"));
        });
    }

    private static void AssertStandard5195xPreparationEqual(
        CompiledAuthoringSessionPreparation expected, CompiledAuthoringSessionPreparation actual)
    {
        Assert.Equal(expected.Succeeded, actual.Succeeded);
        Assert.Equal(expected.SessionIssue, actual.SessionIssue);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
        ActiveSessionSnapshot left = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
        ActiveSessionSnapshot right = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
        Assert.Equal(left.ExecutionAdmitted, right.ExecutionAdmitted);
        Assert.Equal(left.SelectedMapVariant, right.SelectedMapVariant);
        Assert.Equal(left.InputSlotStatuses.Select(static status => status.SlotId),
            right.InputSlotStatuses.Select(static status => status.SlotId));
        Assert.All(left.InputSlotStatuses, expectedStatus =>
        {
            AuthoringInputSlotStatus actualStatus = Assert.Single(right.InputSlotStatuses,
                status => status.SlotId == expectedStatus.SlotId);
            Assert.Equal(expectedStatus.InspectionLifecycle, actualStatus.InspectionLifecycle);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedStatus.Inspection, actualStatus.Inspection, "Inspection"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedStatus.Observation, actualStatus.Observation, "Observation"));
        });
    }
}
