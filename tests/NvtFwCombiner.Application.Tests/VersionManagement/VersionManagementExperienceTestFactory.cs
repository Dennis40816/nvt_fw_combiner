using IUpdateSourceRegistry = Nvt.Core.Launcher.Integration.IUpdateSourceRegistry;
using NvtFwCombiner.Application.VersionManagement;
using System.Runtime.CompilerServices;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Persistence;
using ILauncherMutationFence = Nvt.Core.Launcher.Activation.ILauncherMutationFence;
using IManagedVersionRepository = Nvt.Core.Launcher.Activation.IManagedVersionRepository;
using IUpdateCatalogSource = Nvt.Core.Launcher.Integration.IUpdateCatalogSource;
using LauncherMutationFenceIssue = Nvt.Core.Launcher.Activation.LauncherMutationFenceIssue;
using LauncherMutationProtection = Nvt.Core.Launcher.Activation.LauncherMutationProtection;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using CoreWriter = Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseResult;

[assembly: AssemblyFixture(typeof(NvtFwCombiner.Application.Tests.VersionManagement.ExperienceLeaseWorkspace))]

namespace NvtFwCombiner.Application.Tests.VersionManagement;

internal static class VersionManagementExperienceTestFactory
{
    private static readonly ConditionalWeakTable<IVersionManagerStateStore, string> LeasePaths = [];

    internal static VersionManagementExperience Create(
        ManagedAppVersion currentAppVersion,
        string managedRoot,
        IVersionManagerStateStore stateStore,
        IUpdateCatalogSource catalogSource,
        IManagedVersionRepository repository,
        ILauncherMutationFence launcherFence)
    {
        return Create(
            currentAppVersion,
            managedRoot,
            stateStore,
            catalogSource,
            repository,
            sourceRegistry: null,
            launcherFence);
    }

    internal static VersionManagementExperience Create(
        ManagedAppVersion currentAppVersion,
        string managedRoot,
        IVersionManagerStateStore stateStore,
        IUpdateCatalogSource catalogSource,
        IManagedVersionRepository repository,
        IUpdateSourceRegistry? sourceRegistry = null,
        ILauncherMutationFence? launcherFence = null)
    {
        string path = LeasePaths.GetValue(stateStore,
            static _ => ExperienceLeaseWorkspace.Workspace.PathFor($"{Guid.NewGuid():N}.json"));
        return new VersionManagementExperience(
            currentAppVersion, managedRoot, path,
            new NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceDependencies.StateStore(
                stateStore, path, (timeout, token) => AcquireWriterAsync(stateStore, path, timeout, token)),
            catalogSource, repository, launcherFence ?? ClearLauncherMutationFence.Instance,
            NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation.Product,
            VersionManagementCoreLimits.Value,
            new NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceDependencies.Retention(), sourceRegistry);
    }

    private static async ValueTask<CoreWriter> AcquireWriterAsync(
        IVersionManagerStateStore source, string path, TimeSpan timeout, CancellationToken token)
    {
        using VersionManagerWriteLeaseResult policy = await source.TryAcquireWriteLeaseAsync(timeout, token);
#pragma warning disable CA2000 // Ownership of either Core writer result transfers to the experience.
        return policy.IsAcquired
            ? await Nvt.Core.Launcher.Persistence.FileSystemVersionManagerWriteLease.TryAcquireAsync(path, timeout, token)
            : new(policy.Issue);
#pragma warning restore CA2000
    }

    private sealed class ClearLauncherMutationFence : ILauncherMutationFence
    {
        internal static ClearLauncherMutationFence Instance { get; } = new();

        public ValueTask<LauncherMutationProtection> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new LauncherMutationProtection(
                LauncherMutationFenceIssue.None,
                HasPendingActivation: false,
                ActiveOwner: null,
                LastKnownGoodOwner: null,
                PendingOwners: []));
        }

        public ValueTask<LauncherMutationFenceIssue> RetireLastKnownGoodOwnerAsync(
            ManagedVersionAdmission expectedOwner,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(expectedOwner);
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(LauncherMutationFenceIssue.None);
        }
    }
}

/// <summary>Owns and removes the real Core writer paths used by the retargeted experience tests.</summary>
public sealed class ExperienceLeaseWorkspace : IDisposable
{
    internal static TempWorkspace Workspace { get; } = TempWorkspace.Create("nfc-core-experience");

    /// <summary>Removes writer files after every test in the assembly has released its leases.</summary>
    public void Dispose()
    {
        Workspace.Dispose();
    }
}
