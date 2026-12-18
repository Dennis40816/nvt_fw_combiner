using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>Visible configured-source connection state.</summary>
public enum VersionSourceStatus
{
    /// <summary>No source folder is configured.</summary>
    NotConfigured,
    /// <summary>One current-generation discovery is running.</summary>
    Checking,
    /// <summary>The catalog loaded successfully.</summary>
    Connected,
    /// <summary>The source is missing or unavailable.</summary>
    Offline,
    /// <summary>The configured source exists but the current user cannot read it.</summary>
    PermissionDenied,
    /// <summary>The source catalog or package failed verification.</summary>
    Invalid,
}

/// <summary>Immutable state projected to desktop and launcher consumers.</summary>
public sealed record VersionManagementSnapshot(
    VersionManagerState? State,
    ManagedVersionInventory Inventory,
    UpdateCatalogSnapshot? Catalog,
    VerifiedUpdateCandidate? VerifiedCandidate,
    VersionSourceStatus SourceStatus,
    UpdateCatalogLoadIssue? CatalogIssue,
    long Generation,
    bool ShouldPromptForUpdate,
    VersionManagerStateLoadIssue StateIssue,
    ManagedVersionInventoryReadIssue InventoryIssue = ManagedVersionInventoryReadIssue.None,
    VersionRegistryStatus RegistryStatus = VersionRegistryStatus.NotConfigured,
    UpdateSourceRegistryIssue RegistryIssue = UpdateSourceRegistryIssue.None);

/// <summary>Install operation plus its refreshed version-management snapshot.</summary>
public sealed record VersionInstallOperationResult(
    ManagedVersionInstallResult Install,
    VersionManagementSnapshot Snapshot);

/// <summary>Delete operation plus the revalidated policy and refreshed snapshot.</summary>
public sealed record VersionDeleteOperationResult(
    ManagedVersionDeleteDecision Decision,
    VersionDeleteOperationIssue OperationIssue,
    ManagedVersionDeleteIssue? RepositoryIssue,
    VersionManagementSnapshot Snapshot);

/// <summary>Application-owned outcome for one guarded installed-version delete request.</summary>
public enum VersionDeleteOperationIssue
{
    /// <summary>The exact admitted non-active version was deleted.</summary>
    None,
    /// <summary>Application policy blocked the request before filesystem mutation.</summary>
    PolicyBlocked,
    /// <summary>The last-known-good target requires a separate explicit warning.</summary>
    RollbackConfirmationRequired,
    /// <summary>The repository rejected or could not complete the guarded deletion.</summary>
    RepositoryFailure,
    /// <summary>An activation or recovery transaction blocks deletion, writer/durable state is unavailable, or the mutation journal or commit cannot be saved.</summary>
    StateUnavailable,
}

/// <summary>Typed Application use cases for managed-version Settings and startup coordination.</summary>
public interface IVersionManagementExperience
{
    /// <summary>Loads state and installed inventory without contacting the update source.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="isReadOnly">Reads without acquiring a writer lease or reconciling pending mutations.</param>
    /// <returns>The initial immutable snapshot.</returns>
    ValueTask<VersionManagementSnapshot> InitializeAsync(CancellationToken cancellationToken, bool isReadOnly = false);

    /// <summary>Loads durable state after an exact inherited READY write while the launcher commits.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The durable post-launcher snapshot.</returns>
    ValueTask<VersionManagementSnapshot> InitializeAfterManagedReadyAsync(
        CancellationToken cancellationToken);

    /// <summary>Runs one generation-keyed source check.</summary>
    /// <param name="isAutomatic">Whether a verified newer package may consume the session prompt.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The current generation snapshot.</returns>
    ValueTask<VersionManagementSnapshot> CheckAsync(
        bool isAutomatic,
        CancellationToken cancellationToken);

    /// <summary>Commits a source path once and starts one superseding check.</summary>
    /// <param name="sourceRoot">Confirmed source folder.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The checked snapshot.</returns>
    ValueTask<VersionManagementSnapshot> CommitUpdateSourceAsync(
        string sourceRoot,
        CancellationToken cancellationToken);

    /// <summary>Resumes automatic registry resolution without clearing a durable pin on failure.</summary>
    ValueTask<VersionManagementSnapshot> ResumeRegistryAsync(CancellationToken cancellationToken);

    /// <summary>Verifies the fixed registry and every automatic source without mutating session or durable state.</summary>
    ValueTask<VersionEnvironmentSelfTestResult> RunEnvironmentSelfTestAsync(
        CancellationToken cancellationToken);

    /// <summary>Explicitly installs one catalog version after UI consent.</summary>
    /// <param name="version">Exact catalog version.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The install result and refreshed snapshot.</returns>
    ValueTask<VersionInstallOperationResult> InstallAsync(
        ManagedAppVersion version,
        CancellationToken cancellationToken);

    /// <summary>Deletes one revalidated non-active admitted version after UI confirmation.</summary>
    /// <param name="version">Exact installed version.</param>
    /// <param name="rollbackLossConfirmed">Whether the separate last-known-good warning was confirmed.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The delete decision, adapter result, and refreshed snapshot.</returns>
    ValueTask<VersionDeleteOperationResult> DeleteAsync(
        ManagedAppVersion version,
        bool rollbackLossConfirmed,
        CancellationToken cancellationToken);

    /// <summary>Acknowledges the soft retention reminder without deleting any version.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The refreshed snapshot with the reminder cleared.</returns>
    ValueTask<VersionManagementSnapshot> AcknowledgeRetentionReviewAsync(
        CancellationToken cancellationToken);

    /// <summary>Persists one pending activation after the target inventory row is healthy.</summary>
    /// <param name="version">Exact installed target.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The pending state to hand to the stable launcher.</returns>
    ValueTask<VersionManagerState> PrepareActivationAsync(
        ManagedAppVersion version,
        CancellationToken cancellationToken);

    /// <summary>Clears an unlaunched activation after stable-launcher handoff fails.</summary>
    ValueTask<VersionManagementSnapshot> CancelPendingActivationAsync(
        CancellationToken cancellationToken);
}
