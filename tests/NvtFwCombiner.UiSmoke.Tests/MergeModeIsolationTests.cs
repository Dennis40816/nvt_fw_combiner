// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Each Merge mode keeps, shows and clears only its own accepted session.</summary>
public sealed class MergeModeIsolationTests
{
    /// <summary>Stopping inspections drops only the Customized Merge session; a full clear drops all three.</summary>
    [AvaloniaFact(Timeout = 90000)]
    public async Task EachModeKeepsItsOwnSessionUntilItIsCleared()
    {
        using var workspace = TempWorkspace.Create("merge-mode-isolation");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);

        await host.LoadStandardAsync();
        ActiveSessionSnapshot standard = AssertShown(ExperienceIds.StandardMerge);
        Assert.Null(Accepted(ExperienceIds.AbMerge));
        Assert.Null(Accepted(ExperienceIds.GeneralMerge));

        host.Shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await host.SettleAsync();
        ActiveSessionSnapshot ab = AssertShown(ExperienceIds.AbMerge);
        Assert.Same(standard, Accepted(ExperienceIds.StandardMerge));

        await host.LoadGeneralAsync(workspace);
        _ = AssertShown(ExperienceIds.GeneralMerge);
        Assert.Same(standard, Accepted(ExperienceIds.StandardMerge));
        Assert.Same(ab, Accepted(ExperienceIds.AbMerge));

        host.Shell.Merge.InvalidateInspections(ExperienceIds.StandardMerge);
        host.Shell.Merge.InvalidateInspections(ExperienceIds.AbMerge);
        Assert.NotNull(Accepted(ExperienceIds.GeneralMerge));

        host.Shell.Merge.InvalidateInspections(ExperienceIds.GeneralMerge);
        Assert.Null(Accepted(ExperienceIds.GeneralMerge));

        await host.LoadGeneralAsync(workspace);
        _ = AssertShown(ExperienceIds.GeneralMerge);
        host.Shell.Merge.InvalidateInspections();
        Assert.Same(standard, Accepted(ExperienceIds.StandardMerge));
        Assert.Same(ab, Accepted(ExperienceIds.AbMerge));
        Assert.Null(Accepted(ExperienceIds.GeneralMerge));

        host.Shell.Merge.InvalidateAuthoringSessions();
        Assert.Null(Accepted(ExperienceIds.StandardMerge));
        Assert.Null(Accepted(ExperienceIds.AbMerge));
        Assert.Null(Accepted(ExperienceIds.GeneralMerge));

        ActiveSessionSnapshot? Accepted(string mode)
        {
            return host.Shell.Merge.CaptureRunContext(mode).AcceptedSession;
        }

        ActiveSessionSnapshot AssertShown(string mode)
        {
            ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(Accepted(mode));
            Assert.Equal(mode, accepted.WorkflowId);
            Assert.Same(accepted, host.Shell.Merge.CurrentIssueSession);
            return accepted;
        }
    }

    /// <summary>With no selected mode, Build reports missing inputs instead of reading the Standard session.</summary>
    [AvaloniaFact(Timeout = 90000)]
    public async Task NoSelectedModeCannotReadTheStandardSession()
    {
        using var workspace = TempWorkspace.Create("merge-mode-absent");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        CapabilityActionBlocker? noSession = CapabilityActionReadinessResolver.ResolveActions(
            null, ExperienceIds.StandardMerge, selectionIsCurrent: false, currentReadiness: null).Build.PrimaryBlocker;
        Assert.NotNull(noSession);
        Assert.NotEqual(noSession, host.Shell.Merge.PrimaryBuildBlocker);

        Assert.True(host.Shell.Merge.StageAuthorableModeForCatalogReconciliation(static _ => false));

        Assert.Equal(string.Empty, host.Shell.Merge.SelectedMergeMode);
        Assert.NotNull(host.Shell.Merge.CaptureRunContext(ExperienceIds.StandardMerge).AcceptedSession);
        Assert.Equal(noSession, host.Shell.Merge.PrimaryBuildBlocker);
    }
}
