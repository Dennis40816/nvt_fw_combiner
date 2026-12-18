using NvtFwCombiner.Application.VersionManagement;
using CoreRepository = Nvt.Core.Launcher.Repository.FileSystemInstalledLauncherRepository;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Preserves NFC launcher admission while delegating installed verification and custody to Core.</summary>
internal sealed class FileSystemInstalledLauncherRepository : IInstalledLauncherRepository
{
    private readonly CoreExperienceTranslation _translation = new();
    private readonly CoreRepository _repository;

    internal FileSystemInstalledLauncherRepository()
    {
        _repository = CoreExperienceDependencies.CreateInstalledLauncherRepository(_translation);
    }

    public async ValueTask<InstalledLauncherLaunchResult> AcquireLaunchLeaseAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _repository.AcquireLaunchLeaseAsync(
            managedRoot, _translation.ToCore(admission), cancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<InstalledLauncherResult> VerifyAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await _repository.VerifyAsync(
            managedRoot, _translation.ToCore(admission), cancellationToken).ConfigureAwait(false));
    }
}
