// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Characterizes the state stores' distinct write-failure contracts.</summary>
public sealed class JsonStateStoreWriteContractTests
{
    /// <summary>The same parent-file conflict becomes a launcher issue but remains a version-state exception.</summary>
    [Fact]
    public async Task ParentFileConflictPreservesEachStoresFailureContract()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string blockedParent = workspace.Write("blocked", []);
        string statePath = Path.Combine(blockedParent, "state.json");
        JsonLauncherBootstrapStateStore launcherStore = new(statePath);
        JsonVersionManagerStateStore versionStore = new(statePath);
        LauncherBootstrapState launcherState = LauncherBootstrapState.Create(
            workspace.Root,
            active: null,
            lastKnownGood: null,
            pending: null,
            failed: null);
        VersionManagerState versionState = VersionManagerState.Create(
            updateSource: null,
            activeVersion: null,
            lastKnownGoodVersion: null,
            admissions: [],
            pendingActivation: null,
            failedActivationVersion: null,
            retentionReviewDue: false,
            managedRootIdentity: workspace.Root);

        LauncherBootstrapStateSaveResult result = await launcherStore.TrySaveAsync(
            launcherState,
            TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAnyAsync<IOException>(async () =>
            await versionStore.SaveAsync(versionState, TestContext.Current.CancellationToken));
        Assert.Equal(new LauncherBootstrapStateSaveResult(LauncherBootstrapStateSaveIssue.Unavailable), result);
    }
}
