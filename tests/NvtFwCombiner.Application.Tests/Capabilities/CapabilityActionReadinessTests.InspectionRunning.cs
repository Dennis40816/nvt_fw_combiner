// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;

namespace NvtFwCombiner.Application.Tests.Capabilities;

public sealed partial class CapabilityActionReadinessTests
{
    /// <summary>Runtime refresh carries each pending input lifecycle into both canonical action projections.</summary>
    [Theory]
    [InlineData(AuthoringSlotLifecycle.Checking, CompositionIssuePendingKind.InspectionRunning)]
    [InlineData(AuthoringSlotLifecycle.Empty, CompositionIssuePendingKind.RequiredInput)]
    [InlineData(AuthoringSlotLifecycle.Selected, CompositionIssuePendingKind.RequiredInput)]
    [InlineData(AuthoringSlotLifecycle.Verified, CompositionIssuePendingKind.RequiredInput)]
    [InlineData(AuthoringSlotLifecycle.Warning, CompositionIssuePendingKind.RequiredInput)]
    [InlineData(AuthoringSlotLifecycle.Error, CompositionIssuePendingKind.RequiredInput)]
    [InlineData(null, CompositionIssuePendingKind.RequiredInput)]
    public async Task RuntimeRefreshRetainsTheInputOwnersPendingKind(
        AuthoringSlotLifecycle? lifecycle, CompositionIssuePendingKind expectedKind)
    {
        CapabilityAdmissionSnapshot admission = Admission();
        CapabilityChildReadiness[] children =
            [new("input", ResolvedChildReadiness.PendingInput, inputLifecycle: lifecycle)];
        RuntimeDependencyReadinessRequest request = new(admission.RouteId, admission.CapabilityFingerprint,
            admission.CompilationFingerprint, admission.ResolutionToken, admission.AuthoringRevision, []);
        CapabilityActionAvailability beforeRefresh = CapabilityActionReadinessResolver.ResolveBuildAvailabilityBeforeRuntimeRefresh(
            admission, children, request);

        CapabilityActionReadinessSnapshot refreshed = await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
            admission, children, request, new ColdRuntimeProvider(), 2, static generation => generation == 2,
            TestContext.Current.CancellationToken);

        CapabilityActionBlocker expected = new(
            CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
            "input", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
        {
            InputLifecycle = lifecycle,
        };
        Assert.Equal(expected, Assert.Single(beforeRefresh.Blockers));
        Assert.Equal(expected, Assert.Single(refreshed.Build.Blockers));
        Assert.Equal(expected, Assert.Single(refreshed.Preview.Blockers));
        Assert.Equal(expectedKind, beforeRefresh.PrimaryBlocker!.PendingKind);
        Assert.Equal(expectedKind, refreshed.Build.PrimaryBlocker!.PendingKind);
        Assert.Equal(expectedKind, refreshed.Preview.PrimaryBlocker!.PendingKind);
        Assert.Null(refreshed.Build.PrimaryBlocker.Severity);
        Assert.Null(refreshed.Preview.PrimaryBlocker.Severity);
        Assert.False(beforeRefresh.IsAvailable);
        Assert.False(refreshed.Build.IsAvailable);
        Assert.False(refreshed.Preview.IsAvailable);
        Assert.Equal(2, refreshed.RuntimeDependencyGeneration);
    }

    /// <summary>Both action producers retain complete mixed pending blockers after a real refresh call.</summary>
    [Fact]
    public async Task RuntimeRefreshPreservesMixedPendingBlockersForBothActions()
    {
        CapabilityAdmissionSnapshot admission = Admission();
        CapabilityChildReadiness[] children =
        [
            new("selected", ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Selected),
            new("checking", ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Checking),
            new("empty", ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Empty),
        ];
        RuntimeDependencyReadinessRequest request = new(admission.RouteId, admission.CapabilityFingerprint,
            admission.CompilationFingerprint, admission.ResolutionToken, admission.AuthoringRevision, []);

        CapabilityActionReadinessSnapshot refreshed = await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
            admission, children, request, new ColdRuntimeProvider(), 2, static generation => generation == 2,
            TestContext.Current.CancellationToken);

        CapabilityActionBlocker[] expected =
        [
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "checking", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Checking,
            },
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "empty", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Empty,
            },
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "selected", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Selected,
            },
        ];
        Assert.Equal(expected, refreshed.Build.Blockers);
        Assert.Equal(expected, refreshed.Preview.Blockers);
        Assert.Equal(expected[0], refreshed.Build.PrimaryBlocker);
        Assert.Equal(expected[0], refreshed.Preview.PrimaryBlocker);
        Assert.Equal<CompositionIssuePendingKind?>(
            [CompositionIssuePendingKind.InspectionRunning, CompositionIssuePendingKind.RequiredInput,
                CompositionIssuePendingKind.RequiredInput], refreshed.Build.Blockers.Select(static blocker => blocker.PendingKind));
        Assert.Equal<CompositionIssuePendingKind?>(
            [CompositionIssuePendingKind.InspectionRunning, CompositionIssuePendingKind.RequiredInput,
                CompositionIssuePendingKind.RequiredInput], refreshed.Preview.Blockers.Select(static blocker => blocker.PendingKind));
        Assert.Equal<string?>([null, null, null], refreshed.Build.Blockers.Select(static blocker => blocker.Severity));
        Assert.Equal<string?>([null, null, null], refreshed.Preview.Blockers.Select(static blocker => blocker.Severity));
        Assert.False(refreshed.Build.IsAvailable);
        Assert.False(refreshed.Preview.IsAvailable);
    }

    /// <summary>The child contract rejects lifecycle values outside its closed vocabulary.</summary>
    [Fact]
    public void ChildReadinessRejectsAnUndefinedInputLifecycle()
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CapabilityChildReadiness("input", ResolvedChildReadiness.PendingInput,
                inputLifecycle: (AuthoringSlotLifecycle)int.MaxValue));

        Assert.Equal("inputLifecycle", exception.ParamName);
    }

    /// <summary>Inspection lifecycle alone never creates a pending input refusal.</summary>
    [Theory]
    [InlineData(ResolvedChildReadiness.Ready)]
    [InlineData(ResolvedChildReadiness.NotApplicable)]
    public void CheckingLifecycleDoesNotCreateAPendingRefusalForANonpendingChild(ResolvedChildReadiness readiness)
    {
        CapabilityActionReadinessSnapshot actual = CapabilityActionReadinessResolver.Resolve(Admission(),
            [new CapabilityChildReadiness("input", readiness, inputLifecycle: AuthoringSlotLifecycle.Checking)], Runtime(), 1);

        Assert.Empty(actual.Build.Blockers);
        Assert.Empty(actual.Preview.Blockers);
        Assert.True(actual.Build.IsAvailable);
        Assert.True(actual.Preview.IsAvailable);
    }
}
