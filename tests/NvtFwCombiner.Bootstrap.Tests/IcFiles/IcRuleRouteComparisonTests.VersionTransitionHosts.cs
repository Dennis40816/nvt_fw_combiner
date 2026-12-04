// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares successful preserve-to-version transitions through both public CtrlRAM hosts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>A Standard preserve session transitions to the existing successful version draft before Preview and Build.</summary>
        [Fact]
        public async Task StandardVersionTransitionPublicHostsMatchV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("standard-version-transition");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51929-fw200-single-auto-prj-594-20260717", 0x40000);

            await Comparison.AssertVersionTransitionHostsEqualAsync("NT51929", inputs, null,
                new CtrlRamFirmwareVersionDraftState(0x27, 0x04), 2, workspace);
        }

        /// <summary>An AB preserve session transitions to independent bank edits before Preview and Build.</summary>
        [Fact]
        public async Task AbVersionTransitionPublicHostsMatchV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ab-version-transition");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync("NT51929", 1, workspace);
            AbCtrlRamDraftState preserve = new();
            AbCtrlRamDraftState draft = new(AbCtrlRamBankSelection.Both,
                new CtrlRamFirmwareVersionDraftState(0x27, 0x04), new CtrlRamFirmwareVersionDraftState(0x38, 0x05));

            await Comparison.AssertVersionTransitionHostsEqualAsync("NT51929", inputs, preserve, draft, 4, workspace);
        }
    }

    private async Task AssertVersionTransitionHostsEqualAsync(string ic, Dictionary<string, byte[]> inputs,
        CtrlRamAuthoringDraftState? preserve, CtrlRamAuthoringDraftState draft, int expectedPatches, TempWorkspace workspace)
    {
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        ActiveSessionSnapshot expected = TransitionVersionHost(v2, ic, paths, inputs, preserve, draft);
        ActiveSessionSnapshot actual = TransitionVersionHost(current, ic, paths, inputs, preserve, draft);
        Assert.Equal(expected.AuthoringRevision, actual.AuthoringRevision);
        Assert.Equal(expected.SelectedRouteId, actual.SelectedRouteId);
        Assert.Equal(expected.DraftState, actual.DraftState);
        CapabilityActionReadinessSnapshot expectedReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await v2.CtrlRamAuthoring.GetActionReadinessAsync(ic, "single", paths, expected, TestContext.Current.CancellationToken));
        CapabilityActionReadinessSnapshot actualReadiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await current.CtrlRamAuthoring.GetActionReadinessAsync(ic, "single", paths, actual, TestContext.Current.CancellationToken));
        Assert.Empty(expectedReadiness.Preview.Blockers);
        Assert.Empty(expectedReadiness.Build.Blockers);
        Assert.Empty(actualReadiness.Preview.Blockers);
        Assert.Empty(actualReadiness.Build.Blockers);

        (CompositionRunResult preview, CompositionRunResult build) = await AssertMeasuredAcceptedRunsEqualAsync(
            v2, expected, current, actual, paths, workspace, expectedReadiness, actualReadiness);

        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(actual.ExactCapability);
        Assert.Equal(expectedPatches, capability.CompiledComposition.Plan.OrderedOperations.Count(
            static operation => operation.Kind == CompositionOperationKind.PatchScalar));
        Assert.Equal(expectedPatches, preview.Report.Operations.Count(static operation => operation.Kind == CompositionOperationKind.PatchScalar));
        Assert.Equal(expectedPatches, build.Report.Operations.Count(static operation => operation.Kind == CompositionOperationKind.PatchScalar));
        Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
    }

    private static ActiveSessionSnapshot TransitionVersionHost(CompositionHostServices host, string ic,
        Dictionary<string, string> paths, Dictionary<string, byte[]> inputs, CtrlRamAuthoringDraftState? preserve,
        CtrlRamAuthoringDraftState draft)
    {
        AuthoringSessionState owner = new(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot before = PrepareCtrlRamHost(host, ic, "single", paths, inputs, preserve, owner);
        Assert.Equal(preserve, before.DraftState);
        Assert.DoesNotContain(Assert.IsType<ResolvedCapability>(before.ExactCapability).CompiledComposition.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.PatchScalar);

        CtrlRamAuthoringTransitionResult transitioned = host.CtrlRamAuthoring.TransitionFirmwareVersionCompilation(
            owner, ic, "single", paths, draft);

        Assert.True(transitioned.Succeeded, CompositionExecutionTestSupport.FormatIssues(transitioned.Issues));
        ActiveSessionSnapshot after = Assert.IsType<ActiveSessionSnapshot>(transitioned.Session);
        Assert.Same(after, owner.CurrentSnapshot);
        Assert.NotSame(before, after);
        Assert.True(after.AuthoringRevision.Value > before.AuthoringRevision.Value);
        Assert.NotEqual(before.CompilationFingerprint, after.CompilationFingerprint);
        Assert.Equal(before.CapabilityFingerprint, after.CapabilityFingerprint);
        Assert.Equal(draft, after.DraftState);
        Assert.True(after.HasCurrentInputInspection);
        return after;
    }
}
