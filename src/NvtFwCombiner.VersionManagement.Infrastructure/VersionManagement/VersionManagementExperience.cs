// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.VersionManagement;
using CoreExperience = Nvt.Core.Launcher.Integration.VersionManagementExperience;
using CoreWriter = Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseResult;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;
using ILauncherMutationFence = Nvt.Core.Launcher.Activation.ILauncherMutationFence;
using IManagedVersionRepository = Nvt.Core.Launcher.Activation.IManagedVersionRepository;
using IUpdateCatalogSource = Nvt.Core.Launcher.Integration.IUpdateCatalogSource;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Preserves NFC's experience port while delegating orchestration to Core.</summary>
public sealed class VersionManagementExperience : IVersionManagementExperience, IFreshInstallationCandidateSource, IDisposable
{
    private readonly CoreExperienceTranslation _translation = new();
    private readonly CoreExperience _experience;

    /// <summary>Creates an NFC graph retaining strict persistence and product admission.</summary>
    public VersionManagementExperience(
        ManagedAppVersion currentAppVersion, string managedRoot, JsonVersionManagerStateStore stateStore,
        IUpdateCatalogSource catalogSource, IManagedVersionRepository repository,
        ILauncherMutationFence launcherFence, IUpdateSourceRegistry? sourceRegistry = null)
        : this(currentAppVersion, managedRoot, stateStore, catalogSource, repository, launcherFence,
            ((IManagedSetupRecoveryStateReader)(stateStore ?? throw new ArgumentNullException(nameof(stateStore))))
                .StatePathIdentity, null, sourceRegistry)
    {
    }

    internal VersionManagementExperience(
        ManagedAppVersion currentAppVersion, string managedRoot, IVersionManagerStateStore stateStore,
        IUpdateCatalogSource catalogSource, IManagedVersionRepository repository,
        ILauncherMutationFence launcherFence, string statePath,
        Func<TimeSpan, CancellationToken, ValueTask<CoreWriter>>? acquireWriter,
        IUpdateSourceRegistry? sourceRegistry = null)
    {
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(catalogSource);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(launcherFence);
        _experience = new(currentAppVersion, managedRoot, statePath,
            new CoreExperienceDependencies.StateStore(stateStore, _translation, statePath,
                acquireWriter ?? ((timeout, token) => Nvt.Core.Launcher.Persistence.FileSystemVersionManagerWriteLease
                    .TryAcquireAsync(statePath, timeout, token))),
            catalogSource, repository, launcherFence, Product, Limits, new CoreExperienceDependencies.Retention(),
            sourceRegistry switch
            {
                null => null,
                ReplicatedUpdateSourceRegistry replicated => replicated.CoreRegistry,
                _ => new CoreExperienceDependencies.Registry(sourceRegistry, _translation),
            });
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> InitializeAsync(CancellationToken cancellationToken, bool isReadOnly = false)
    {
        return _translation.ToNfc(await _experience.InitializeAsync(cancellationToken, isReadOnly).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> InitializeAfterManagedReadyAsync(CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.InitializeAfterManagedReadyAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> CheckAsync(bool isAutomatic, CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.CheckAsync(isAutomatic, cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> CommitUpdateSourceAsync(string sourceRoot, CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.CommitUpdateSourceAsync(sourceRoot, cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> ResumeRegistryAsync(CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.ResumeRegistryAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionEnvironmentSelfTestResult> RunEnvironmentSelfTestAsync(CancellationToken cancellationToken)
    {
        return ToNfc(await _experience.RunEnvironmentSelfTestAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionInstallOperationResult> InstallAsync(ManagedAppVersion version, CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.InstallAsync(version, cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionDeleteOperationResult> DeleteAsync(
        ManagedAppVersion version, bool rollbackLossConfirmed, CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.DeleteAsync(
            version, rollbackLossConfirmed, cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> AcknowledgeRetentionReviewAsync(CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.AcknowledgeRetentionReviewAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagerState> PrepareActivationAsync(ManagedAppVersion version, CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.PrepareActivationAsync(version, cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<VersionManagementSnapshot> CancelPendingActivationAsync(CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.CancelPendingActivationAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<FreshInstallationCandidateResult> InspectFreshInstallationAsync(CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.InspectFreshInstallationAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<FreshInstallationCandidateResult> ReverifyFreshInstallationAsync(
        FreshInstallationCandidate expected, CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _experience.ReverifyFreshInstallationAsync(
            _translation.ToCore(expected), cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _experience.Dispose();
    }
}
