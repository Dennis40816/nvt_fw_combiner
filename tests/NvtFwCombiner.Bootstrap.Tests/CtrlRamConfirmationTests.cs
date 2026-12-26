using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CtrlRAM Build confirmation against captured NT51925 FW2 inputs.</summary>
public sealed partial class CtrlRamConfirmationTests
{
    private const string Ic = "NT51925";
    private const string Vn = "replace-ctrlram-vn";

    /// <summary>The numeric request survives a derived Cascade plan and a conflicting number cannot replace it.</summary>
    [Fact]
    public async Task NumericRequestConfirmsTheInspectedCascadeAndRejectsAContradiction()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) =
            Nt51925CtrlRamCountTests.Inputs(Nt51925CtrlRamCountTests.CreateReference(2, 2, 0x40000));
        var authoring = (CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring;
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = InspectAndAdopt(authoring, session, "2", paths, bytes);
        Assert.Equal("cascade", Assert.Single(accepted.ExactCapability!.CtrlRamExecutionPlan!.IcNumberSelection.Parts));

        AuthoringSessionState candidate = session.Fork();
        CtrlRamAuthoringTransitionResult confirmed =
            authoring.TransitionFirmwareVersionCompilation(candidate, Ic, "2", paths, null);
        Assert.True(confirmed.Succeeded, CompositionExecutionTestSupport.FormatIssues(confirmed.Issues));
        Assert.Same(accepted, confirmed.Session);
        Assert.NotNull(await authoring.GetActionReadinessAsync(Ic, "2", paths, accepted, TestContext.Current.CancellationToken));

        CtrlRamAuthoringTransitionResult refused =
            authoring.TransitionFirmwareVersionCompilation(candidate, Ic, "3", paths, null);
        Assert.False(refused.Succeeded);
        Assert.Contains(refused.Issues, static issue =>
            issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch && issue.OperationId == "number");
        Assert.Null(await authoring.GetActionReadinessAsync(Ic, "3", paths, accepted, TestContext.Current.CancellationToken));
        Assert.Same(accepted, candidate.CurrentSnapshot);
    }

    /// <summary>Changing the IC or clearing the only source cannot confirm a previously complete selection.</summary>
    [Fact]
    public void ChangedIcOrRemovedSourceKeepsTheOriginalRefusal()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) =
            Nt51925CtrlRamCountTests.Inputs(Nt51925CtrlRamCountTests.CreateReference(2, 1, 0x40000));
        ICtrlRamAuthoring authoring = BootstrapTestHost.Canonical.CtrlRamAuthoring;
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            authoring.PrepareSession(session, Ic, "single", paths, bytes).AcceptedSession);

        CtrlRamAuthoringTransitionResult changedIc =
            authoring.TransitionFirmwareVersionCompilation(session, "NT51926", "single", paths, null);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, Assert.Single(changedIc.Issues).Code);
        Assert.True(paths.Remove(Vn));
        CtrlRamAuthoringTransitionResult missing =
            authoring.TransitionFirmwareVersionCompilation(session, Ic, "single", paths, null);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput, Assert.Single(missing.Issues).Code);
        Assert.Same(accepted, session.CurrentSnapshot);
    }

    /// <summary>A new path needs inspection even if the previous capture has exactly the required length.</summary>
    [Theory]
    [InlineData(CompositionSlotIds.ReplaceBase)]
    [InlineData(Vn)]
    public async Task PathChangeRejectsConfirmationWithoutReplacingTheAcceptedSession(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) =
            Nt51925CtrlRamCountTests.Inputs(Nt51925CtrlRamCountTests.CreateReference(2, 1, 0x40000));
        ICtrlRamAuthoring authoring = BootstrapTestHost.Canonical.CtrlRamAuthoring;
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            authoring.PrepareSession(session, Ic, "single", paths, bytes).AcceptedSession);
        paths[input] = Path.GetFullPath("different.bin");

        CtrlRamAuthoringTransitionResult refused =
            authoring.TransitionFirmwareVersionCompilation(session, Ic, "single", paths, null);

        Assert.False(refused.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, Assert.Single(refused.Issues).Code);
        Assert.Null(await authoring.GetActionReadinessAsync(Ic, "single", paths, accepted, TestContext.Current.CancellationToken));
        Assert.Same(accepted, session.CurrentSnapshot);
    }

    /// <summary>Changing the draft matches direct preparation and confirming equal values keeps the same revision.</summary>
    [Fact]
    public void VersionConfirmationUsesTheAcceptedBytesAndMatchesFreshPreparation()
    {
        byte[] reference = Nt51925CtrlRamCountTests.CreateReference(2, 1, 0x40000);
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Nt51925CtrlRamCountTests.Inputs(reference);
        ICtrlRamAuthoring authoring = BootstrapTestHost.Canonical.CtrlRamAuthoring;
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        var edit = new CtrlRamFirmwareVersionDraftState(0x27, 0x04);
        ActiveSessionSnapshot original = Assert.IsType<ActiveSessionSnapshot>(
            authoring.PrepareSession(session, Ic, "single", paths, bytes).AcceptedSession);
        ActiveSessionSnapshot direct = Assert.IsType<ActiveSessionSnapshot>(
            authoring.PrepareSession(new(ExperienceIds.CtrlRamReplace), Ic, "single", paths, bytes, edit).AcceptedSession);
        reference[0x100] ^= 1;
        bytes[Vn][0] ^= 1;

        CtrlRamAuthoringTransitionResult changed =
            authoring.TransitionFirmwareVersionCompilation(session, Ic, "single", paths, edit);

        Assert.True(changed.Succeeded, CompositionExecutionTestSupport.FormatIssues(changed.Issues));
        ActiveSessionSnapshot edited = Assert.IsType<ActiveSessionSnapshot>(changed.Session);
        Assert.Equal(original.CapabilityFingerprint, edited.CapabilityFingerprint);
        Assert.NotEqual(original.CompilationFingerprint, edited.CompilationFingerprint);
        Assert.Equal(direct.CompilationFingerprint, edited.CompilationFingerprint);
        Assert.Equal(edit, edited.DraftState);
        Assert.Equal(original.Slots.Select(static slot => (slot.DefinitionId, slot.FileStamp)),
            edited.Slots.Select(static slot => (slot.DefinitionId, slot.FileStamp)));
        CtrlRamAuthoringTransitionResult repeated = authoring.TransitionFirmwareVersionCompilation(
            session, Ic, "single", paths, new CtrlRamFirmwareVersionDraftState(0x27, 0x04));
        Assert.Same(edited, repeated.Session);
    }

    /// <summary>Reinspection under the same paths publishes fresh whole-file identities for both sources.</summary>
    [Fact]
    public void ReinspectionReplacesSameLengthCapturesAndSelectsTheNewLayout()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) =
            Nt51925CtrlRamCountTests.Inputs(Nt51925CtrlRamCountTests.CreateReference(2, 1, 0x40000));
        var authoring = (CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring;
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot first = InspectAndAdopt(authoring, session, "single", paths, bytes);
        bytes[CompositionSlotIds.ReplaceBase][0x100] ^= 1;
        bytes[Vn][0] ^= 1;

        ActiveSessionSnapshot changed = InspectAndAdopt(authoring, session, "single", paths, bytes);

        Assert.NotEqual(first.AuthoringRevision, changed.AuthoringRevision);
        Assert.All(changed.InputSlotStatuses, status =>
        {
            string key = status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase ? CompositionSlotIds.ReplaceBase : Vn;
            Assert.Equal(FileStamp.FromBytes(bytes[key]), status.FileStamp);
            Assert.NotEqual(Assert.Single(first.InputSlotStatuses, old => old.SlotId == status.SlotId).FileStamp, status.FileStamp);
        });
        bytes[CompositionSlotIds.ReplaceBase] = Nt51925CtrlRamCountTests.CreateReference(2, 1, 0x30000);
        ActiveSessionSnapshot tp = InspectAndAdopt(authoring, session, "single", paths, bytes);
        Assert.Equal(0x40000, changed.ExactCapability!.CompiledComposition.Plan.OutputInitialization.Capacity);
        Assert.Equal(0x30000, tp.ExactCapability!.CompiledComposition.Plan.OutputInitialization.Capacity);
        Assert.NotEqual(changed.CompilationFingerprint, tp.CompilationFingerprint);
    }

    private static ActiveSessionSnapshot InspectAndAdopt(CtrlRamAuthoringExperience authoring, AuthoringSessionState session,
        string number, Dictionary<string, string> paths, Dictionary<string, byte[]> bytes)
    {
        long revision = session.CurrentAuthoringRevision.Value;
        FirmwareInspectionStatusBatch batch = authoring.InspectInputSlots(Ic,
            [new("base", paths[CompositionSlotIds.ReplaceBase], CtrlRamRequest: new(number),
                AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase, AuthoringRevision: revision),
             new("vn", paths[Vn], AddressSpaceId: Vn, AuthoringRevision: revision)],
            path => bytes[path == paths[CompositionSlotIds.ReplaceBase] ? CompositionSlotIds.ReplaceBase : Vn]);
        Assert.Empty(batch.Issues);
        AuthoringSessionTransitionResult result = authoring.AdoptInspectedBatch(
            session, batch.Catalog!, [.. batch.Statuses.Values], batch.CtrlRamBaseInspection);
        Assert.True(result.Succeeded, result.Issue?.Message);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(result.Snapshot);
        Assert.True(accepted.HasCurrentInputInspection);
        return accepted;
    }
}
