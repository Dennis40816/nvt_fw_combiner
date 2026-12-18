using NvtFwCombiner.Application.VersionManagement;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using CoreRepository = Nvt.Core.Launcher.Repository.FileSystemInstalledLauncherRepository;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Preserves NFC launcher admission while delegating installed verification and custody to Core.</summary>
internal sealed class FileSystemInstalledLauncherRepository : IInstalledLauncherRepository
{
    private readonly CoreExperienceTranslation _translation = new();
    private readonly CoreRepository _repository;

    internal FileSystemInstalledLauncherRepository()
    {
        _repository = CoreExperienceDependencies.CreateInstalledLauncherRepository();
    }

    public async ValueTask<InstalledLauncherLaunchResult> AcquireLaunchLeaseAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _repository.AcquireLaunchLeaseAsync(
            managedRoot, admission, cancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<InstalledLauncherResult> VerifyAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _repository.VerifyAsync(
            managedRoot, admission, cancellationToken).ConfigureAwait(false));
    }
}
