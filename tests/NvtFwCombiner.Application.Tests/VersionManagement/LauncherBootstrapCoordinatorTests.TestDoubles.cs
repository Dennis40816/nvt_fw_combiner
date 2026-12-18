using NvtFwCombiner.Application.VersionManagement;
using IManagedExecutableLaunchLease = Nvt.Core.Launcher.Contracts.IManagedExecutableLaunchLease;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

public sealed partial class LauncherBootstrapCoordinatorTests
{
    private sealed class RecordingLauncherRepository(params ManagedLauncherIdentity[] identities)
        : IInstalledLauncherRepository
    {
        public InstalledLauncherIssue ForcedIssue { get; init; }
        public Dictionary<ManagedAppVersion, InstalledLauncherIssue> Issues { get; } = [];
        public int VerifyCount { get; private set; }

        public ValueTask<InstalledLauncherResult> VerifyAsync(
            string managedRoot,
            ManagedVersionAdmission admission,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            VerifyCount++;
            ManagedLauncherIdentity? identity = identities.SingleOrDefault(
                candidate => candidate.OwnerAppVersion == admission.Version);
            InstalledLauncherIssue issue = Issues.GetValueOrDefault(admission.Version, ForcedIssue);
            return ValueTask.FromResult(issue == InstalledLauncherIssue.None && identity is not null
                ? new InstalledLauncherResult(identity, InstalledLauncherIssue.None)
                : new InstalledLauncherResult(null, issue == InstalledLauncherIssue.None
                    ? InstalledLauncherIssue.Unavailable
                    : issue));
        }

        public async ValueTask<InstalledLauncherLaunchResult> AcquireLaunchLeaseAsync(
            string managedRoot,
            ManagedVersionAdmission admission,
            CancellationToken cancellationToken)
        {
            InstalledLauncherResult verified = await VerifyAsync(
                managedRoot,
                admission,
                cancellationToken);
            return verified.IsVerified
                ? new(verified.Identity, NoOpExecutableLease.Instance, InstalledLauncherIssue.None)
                : new(null, null, verified.Issue);
        }
    }

    private sealed class NoOpExecutableLease : IManagedExecutableLaunchLease
    {
        internal static readonly NoOpExecutableLease Instance = new();
        public string ExecutablePath => "NvtFwCombiner.Launcher.exe";
        public string WorkingDirectory => ".";
        public bool TryValidateForStart()
        {
            return true;
        }
        public void Dispose() { }
    }
}
