// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains V2 outer-reference admission and its ordered diagnostics through both public hosts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>
        /// Trailing bytes, a missing byte and nonzero tails retain the complete V2 refusal. Accepted lengths
        /// are attached only when the route declares no reference envelope.
        /// </summary>
        [Theory]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x37001, 0, true)]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x36FFF, 0, true)]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x3FFFF, 0, true)]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x37023, 0x23, true)]
        [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", 0x37001, 0, true)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x40001, 0, false)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x3FFFF, 0, false)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x40023, 0x23, false)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x40001, 0, false)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x3FFFF, 0, false)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x40023, 0x23, false)]
        public async Task CtrlRamPublicHostReferenceLengthRefusalsMatchV2(
            string ic, string caseId, int referenceLength, int nonzeroTailLength, bool referenceEnvelope)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-reference-length");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, referenceLength);
            inputs[CompositionSlotIds.ReplaceBase].AsSpan(referenceLength - nonzeroTailLength).Fill(0xA5);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs);

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.Null(expected.AcceptedSession);
            Assert.Null(actual.AcceptedSession);
            Assert.NotEmpty(expected.Issues);
            Assert.Equal(expected.Issues.Select(static issue => (issue.Code, issue.Severity, issue.OperationId, issue.Message)),
                actual.Issues.Select(static issue => (issue.Code, issue.Severity, issue.OperationId, issue.Message)));

            InputDiagnosticEvidence? expectedEvidence = await ReferenceLengthEvidenceAsync(v2, ic, paths);
            InputDiagnosticEvidence? actualEvidence = await ReferenceLengthEvidenceAsync(current, ic, paths);
            Assert.Equal(expectedEvidence, actualEvidence);
            bool acceptedSetRefusal = expected.Issues.Any(static issue =>
                issue.Message.Contains("accepted exact reference lengths", StringComparison.Ordinal));
            // A reference envelope also accepts longer references, so its exact lengths are never a complete set.
            Assert.Equal(acceptedSetRefusal && !referenceEnvelope, expectedEvidence?.AllowedLengths is not null);
            Assert.DoesNotContain(referenceLength, expectedEvidence?.AllowedLengths ?? []);
        }

        private static async Task<InputDiagnosticEvidence?> ReferenceLengthEvidenceAsync(
            CompositionHostServices host, string ic, Dictionary<string, string> paths)
        {
            FirmwareInspectionSnapshotInput[] inputs =
            [
                .. paths.Select(static pair => pair.Key == CompositionSlotIds.ReplaceBase
                    ? new FirmwareInspectionSnapshotInput(pair.Key, pair.Value,
                        CtrlRamRequest: new CtrlRamInspectionRequest("single"),
                        CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)
                    : new FirmwareInspectionSnapshotInput(pair.Key, pair.Value, CtrlRamReplaceAddressSpaceId: pair.Key)),
            ];
            FirmwareInspectionBatchResult batch = await host.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                ic, inputs, TestContext.Current.CancellationToken);
            return batch.InspectionsById[CompositionSlotIds.ReplaceBase].AuthoringCompilationFindings
                .SingleOrDefault(static finding => finding.Issue?.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch &&
                    finding.Identity.SlotId == CompositionSlotIds.ReplaceBase)
                ?.DiagnosticEvidence;
        }

        /// <summary>An admitted nonzero envelope tail retains complete preview and build bytes.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x40000)]
        [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", 0x80000)]
        public async Task CtrlRamPublicHostNonzeroReferenceTailMatchesV2(string ic, string caseId, int templateLength)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-nonzero-reference-tail");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, templateLength + 0x23);
            inputs[CompositionSlotIds.ReplaceBase].AsSpan(templateLength).Fill(0xA5);

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, "single", inputs, null, workspace);
        }
    }
}
