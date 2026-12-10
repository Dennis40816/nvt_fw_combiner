// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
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

        /// <summary>Canonical and resized inputs retain independent complete output and per-length execution evidence.</summary>
        [Theory]
        [InlineData("NT51950", "51950", 0x40000)]
        [InlineData("NT51950", "51950", 0x80000)]
        [InlineData("NT51950", "51950", 0x100000)]
        [InlineData("NT51950", "51950", 0x3FFFF)]
        [InlineData("NT51950", "51950", 0x60000)]
        [InlineData("NT51950", "51950", 0x100001)]
        [InlineData("NT51951", "51951", 0x40000)]
        [InlineData("NT51951", "51951", 0x80000)]
        [InlineData("NT51951", "51951", 0x100000)]
        [InlineData("NT51951", "51951", 0x3FFFF)]
        [InlineData("NT51951", "51951", 0x60000)]
        [InlineData("NT51951", "51951", 0x100001)]
        public async Task StandardMerge5195xPublicHostMatchesIndependentBytesAndEvidence(string ic, string referenceIc, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            await Comparison.AssertCapacityFreeStandardHostAsync(ic, referenceIc, length);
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
            string layout = ic == "NT51950" ? "nt51950-standard-merge-256k" : "nt51951-standard-merge-512k";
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

        /// <summary>The removed DP minimum accepts the former refusal through the public host with independent bytes.</summary>
        [Theory]
        [InlineData("NT51950")]
        [InlineData("NT51951")]
        public async Task StandardMerge5195xShortEnvelopeMatchesIndependentOutput(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            await Comparison.AssertCapacityFreeStandardHostAsync(ic, ic == "NT51950" ? "51950" : "51951", 0x36FFF);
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
            CompiledInputArtifactInspectionResult expectedInspection = Assert.IsType<CompiledInputArtifactInspectionResult>(expectedStatus.Inspection);
            CompiledInputArtifactInspectionResult actualInspection = Assert.IsType<CompiledInputArtifactInspectionResult>(actualStatus.Inspection);
            if (pair.Key == "dp-input")
            {
                Assert.Equal([expectedInspection.ActualLength], expectedInspection.ExpectedOuterLengths);
                Assert.Empty(actualInspection.ExpectedOuterLengths);
                expectedInspection = expectedInspection with { ExpectedOuterLengths = [] };
            }
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedInspection, actualInspection, "Inspection"));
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
        Assert.Equal(left.SelectedMapVariant?.StartsWith("nt51951-standard-merge-", StringComparison.Ordinal) == true
            ? "nt51951-standard-merge-512k" : left.SelectedMapVariant, right.SelectedMapVariant);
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
