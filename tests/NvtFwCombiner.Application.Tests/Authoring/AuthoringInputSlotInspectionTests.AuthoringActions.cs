// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

// The action rule reads only whether the session is current, so one accepted synthetic session serves every workflow.
public sealed partial class AuthoringInputSlotInspectionTests
{
    /// <summary>Build settings open while Build still reports why it cannot run.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    public void BuildSettingsOpenBeforeBuildIsAdmitted(string workflowId)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();
        CapabilityActionReadinessSnapshot readiness = ActionReadiness(session, buildIsAvailable: false);

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, readiness);

        Assert.True(actions.CanPreview);
        Assert.True(actions.CanOpenBuildSettings);
        Assert.Same(readiness.Build, actions.Build);
        Assert.False(actions.Build.IsAvailable);
    }

    /// <summary>CtrlRAM Replace previews first and opens Build settings only after Build is admitted.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CtrlRamBuildSettingsWaitForBuild(bool buildIsAvailable)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();
        CapabilityActionReadinessSnapshot readiness = ActionReadiness(session, buildIsAvailable: buildIsAvailable);

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, ExperienceIds.CtrlRamReplace, selectionIsCurrent: true, readiness);

        Assert.True(actions.CanPreview);
        Assert.Equal(buildIsAvailable, actions.CanOpenBuildSettings);
        Assert.Same(readiness.Build, actions.Build);
    }

    /// <summary>An incomplete screen selection blocks the page and leaves the Build reasons unchanged.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public void IncompleteSelectionBlocksBuildSettings(string workflowId)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();
        CapabilityActionReadinessSnapshot readiness = ActionReadiness(session);

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: false, readiness);

        Assert.False(actions.CanPreview);
        Assert.False(actions.CanOpenBuildSettings);
        Assert.Same(readiness.Build, actions.Build);
    }

    /// <summary>Inputs that are absent or not inspected block the workflows that read files into fixed slots.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public void InputsWithoutCurrentInspectionBlockBuildSettings(string workflowId)
    {
        var pending = new AuthoringSessionState(ExperienceIds.StandardMerge);
        Assert.True(pending.Activate(AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
            CreateCapability(ExperienceIds.StandardMerge))).Succeeded);
        ActiveSessionSnapshot session = pending.CurrentSnapshot!;
        Assert.False(session.HasCurrentInputInspection);

        AuthoringActions notInspected = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, ActionReadiness(session));
        AuthoringActions noSession = CapabilityActionReadinessResolver.ResolveActions(
            session: null, workflowId, selectionIsCurrent: true, currentReadiness: null);

        Assert.False(notInspected.CanPreview);
        Assert.False(notInspected.CanOpenBuildSettings);
        Assert.False(noSession.CanPreview);
        Assert.False(noSession.CanOpenBuildSettings);
        Assert.Equal(workflowId, noSession.Build.PrimaryBlocker!.SubjectId);
    }

    /// <summary>Only workflows with a runtime refresh wait for it, and Build keeps its reasons from before the refresh.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, true)]
    [InlineData(ExperienceIds.AbMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    [InlineData(ExperienceIds.CtrlRamReplace, false)]
    public void MissingReadinessBlocksOnlyRefreshedWorkflows(string workflowId, bool expected)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, currentReadiness: null);

        Assert.Equal(expected, actions.CanPreview);
        Assert.Equal(expected, actions.CanOpenBuildSettings);
        Assert.Equal(
            CapabilityActionReadinessResolver.ResolveBuildAvailability(session, workflowId).Blockers,
            actions.Build.Blockers);
    }

    /// <summary>A blocked Preview keeps Build settings closed for workflows with a runtime refresh.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, true)]
    [InlineData(ExperienceIds.AbMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    [InlineData(ExperienceIds.CtrlRamReplace, false)]
    public void BlockedPreviewBlocksBuildSettings(string workflowId, bool expected)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, ActionReadiness(session, previewIsAvailable: false));

        Assert.Equal(expected, actions.CanPreview);
        Assert.Equal(expected, actions.CanOpenBuildSettings);
    }

    /// <summary>Readiness from another revision neither opens an action nor supplies the Build reasons.</summary>
    [Theory]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public void ReadinessFromAnotherRevisionOpensNoAction(string workflowId)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();
        CapabilityActionReadinessSnapshot current = ActionReadiness(session, buildIsAvailable: false);
        CapabilityActionReadinessSnapshot other = current with
        {
            PublicationIdentity = current.PublicationIdentity with
            {
                AuthoringRevision = new AuthoringRevision(session.AuthoringRevision.Value + 1),
            },
        };

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, other);

        Assert.False(actions.CanPreview);
        Assert.False(actions.CanOpenBuildSettings);
        Assert.NotSame(other.Build, actions.Build);
    }

    /// <summary>A workflow without an action rule stays closed.</summary>
    [Fact]
    public void WorkflowWithoutAnActionRuleStaysClosed()
    {
        ActiveSessionSnapshot session = AcceptedActionSession();

        Assert.False(CapabilityActionReadinessResolver.ResolveActions(
            session, ExperienceIds.DpReplace, selectionIsCurrent: true, ActionReadiness(session)).CanOpenBuildSettings);
    }

    private static ActiveSessionSnapshot AcceptedActionSession()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared = new CompiledAuthoringWorkflowService(
            new FixedCapabilityResolver(capability, prerequisiteSlotId: null)).PrepareExactSession(
            "NT-HEADLESS",
            new AuthoringSessionState(ExperienceIds.StandardMerge),
            [
                .. capability.CompiledComposition.V2Details.InputContract.SpaceBindings.Select(static binding =>
                    new CompiledAuthoringSelectedInput(binding.AddressSpaceId, "source.bin", new byte[4])),
            ]);
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        Assert.True(session.HasCurrentInputInspection);
        return session;
    }

    private static CapabilityActionReadinessSnapshot ActionReadiness(
        ActiveSessionSnapshot session,
        bool previewIsAvailable = true,
        bool buildIsAvailable = true)
    {
        CapabilityActionAvailability available = new([]);
        CapabilityActionAvailability blocked = CapabilityActionReadinessResolver.ResolveWorkflowSelectionPending();
        return new CapabilityActionReadinessSnapshot(
            session.PublicationIdentity,
            runtimeDependencyGeneration: 1,
            previewIsAvailable ? available : blocked,
            buildIsAvailable ? available : blocked);
    }
}
