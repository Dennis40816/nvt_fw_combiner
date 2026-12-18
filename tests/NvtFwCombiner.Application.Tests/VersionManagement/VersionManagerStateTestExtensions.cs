using Nvt.Core.Launcher.Activation;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Rebuilds one public Core state with a single replaced field for test setup.</summary>
internal static class VersionManagerStateTestExtensions
{
    /// <summary>Replaces the pending mutation.</summary>
    /// <param name="state">The state to copy.</param>
    /// <param name="pendingMutation">The replacement mutation.</param>
    /// <returns>The validated copy.</returns>
    internal static VersionManagerState WithPendingMutation(
        this VersionManagerState state,
        PendingManagedVersionMutation? pendingMutation)
    {
        return Rebuild(state, state.UpdateSource, state.RetentionReviewDue, pendingMutation, state.SourceRegistryState);
    }

    /// <summary>Replaces the retention-review flag.</summary>
    /// <param name="state">The state to copy.</param>
    /// <param name="retentionReviewDue">The replacement flag.</param>
    /// <returns>The validated copy.</returns>
    internal static VersionManagerState WithRetentionReviewDue(this VersionManagerState state, bool retentionReviewDue)
    {
        return Rebuild(state, state.UpdateSource, retentionReviewDue, state.PendingMutation, state.SourceRegistryState);
    }

    /// <summary>Replaces the update source and registry authority.</summary>
    /// <param name="state">The state to copy.</param>
    /// <param name="updateSource">The replacement source.</param>
    /// <param name="sourceRegistryState">The replacement registry authority.</param>
    /// <returns>The validated copy.</returns>
    internal static VersionManagerState WithUpdateSource(
        this VersionManagerState state,
        string? updateSource,
        VersionSourceRegistryState? sourceRegistryState)
    {
        return Rebuild(state, updateSource, state.RetentionReviewDue, state.PendingMutation, sourceRegistryState);
    }

    private static VersionManagerState Rebuild(
        VersionManagerState state,
        string? updateSource,
        bool retentionReviewDue,
        PendingManagedVersionMutation? pendingMutation,
        VersionSourceRegistryState? sourceRegistryState)
    {
        return VersionManagerState.Create(
            updateSource,
            state.ActiveVersion,
            state.LastKnownGoodVersion,
            state.Admissions,
            state.PendingActivation,
            state.FailedActivationVersion,
            retentionReviewDue,
            pendingMutation,
            state.ManagedRootIdentity,
            sourceRegistryState);
    }
}
