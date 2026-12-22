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

        Assert.True(actions.CanOpenBuildSettings);
        Assert.Same(readiness.Build, actions.Build);
        Assert.False(actions.Build.IsAvailable);
    }

    /// <summary>An incomplete screen selection blocks the page and leaves the Build reasons unchanged.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    public void IncompleteSelectionBlocksBuildSettings(string workflowId)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();
        CapabilityActionReadinessSnapshot readiness = ActionReadiness(session);

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: false, readiness);

        Assert.False(actions.CanOpenBuildSettings);
        Assert.Same(readiness.Build, actions.Build);
    }

    /// <summary>Inputs that are absent or not inspected block the workflows that read files into fixed slots.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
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

        Assert.False(notInspected.CanOpenBuildSettings);
        Assert.False(noSession.CanOpenBuildSettings);
        Assert.Equal(workflowId, noSession.Build.PrimaryBlocker!.SubjectId);
    }

    /// <summary>Only workflows with a runtime refresh wait for it, and Build keeps its reasons from before the refresh.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, true)]
    [InlineData(ExperienceIds.AbMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    public void MissingReadinessBlocksOnlyRefreshedWorkflows(string workflowId, bool expected)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, currentReadiness: null);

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
    public void BlockedPreviewBlocksBuildSettings(string workflowId, bool expected)
    {
        ActiveSessionSnapshot session = AcceptedActionSession();

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, workflowId, selectionIsCurrent: true, ActionReadiness(session, previewIsAvailable: false));

        Assert.Equal(expected, actions.CanOpenBuildSettings);
    }

    /// <summary>AB readiness from another revision neither opens Build settings nor supplies the Build reasons.</summary>
    [Fact]
    public void ReadinessFromAnotherRevisionDoesNotOpenAbBuildSettings()
    {
        ActiveSessionSnapshot session = AcceptedActionSession();
        CapabilityActionReadinessSnapshot other = ActionReadiness(session, buildIsAvailable: false) with
        {
            AuthoringRevision = new AuthoringRevision(session.AuthoringRevision.Value + 1),
        };

        AuthoringActions actions = CapabilityActionReadinessResolver.ResolveActions(
            session, ExperienceIds.AbMerge, selectionIsCurrent: true, other);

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
            session.SelectedRouteId,
            session.CapabilityFingerprint,
            session.CompilationFingerprint!,
            session.ResolutionToken,
            session.AuthoringRevision,
            RuntimeDependencyGeneration: 1,
            previewIsAvailable ? available : blocked,
            buildIsAvailable ? available : blocked);
    }
}
