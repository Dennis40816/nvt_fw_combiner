using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>OS-backed exclusive writer for one exact canonical state path.</summary>
internal static class FileSystemVersionManagerWriteLease
{
    internal static async ValueTask<VersionManagerWriteLeaseResult> TryAcquireAsync(
        string statePath,
        TimeSpan waitTimeout,
        CancellationToken cancellationToken)
    {
        Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseResult lease =
            await Nvt.Core.Launcher.Persistence.FileSystemVersionManagerWriteLease.TryAcquireAsync(
                statePath, waitTimeout, cancellationToken).ConfigureAwait(false);
        if (lease.IsAcquired)
        {
#pragma warning disable CA2000 // Ownership transfers to VersionManagerWriteLeaseResult.
            return new(VersionManagerWriteLeaseIssue.None, new FileSystemVersionManagerWriteLeaseCustody(lease));
#pragma warning restore CA2000
        }
        lease.Dispose();
        return new((VersionManagerWriteLeaseIssue)lease.Issue);
    }

    // The parent derives its product Job name from the exact writer path.
    internal static string GetLockPath(string statePath)
    {
        string fullPath = Path.GetFullPath(statePath);
        string full = Path.TrimEndingDirectorySeparator(fullPath);
        string identity = OperatingSystem.IsWindows() ? full.ToUpperInvariant() : full;
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        string directory = Path.GetDirectoryName(fullPath) ??
            throw new ArgumentException("Version-manager state has no parent directory.", nameof(statePath));
        return Path.Combine(
            directory,
            $".{Path.GetFileName(statePath)}.{hash[..24]}.writer.lock");
    }

    private sealed class FileSystemVersionManagerWriteLeaseCustody(
        Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseResult lease) : IVersionManagerWriteLeaseCustody
    {
        public bool HoldsStatePath(string statePath)
        {
            return lease.HoldsStatePath(statePath);
        }

        public void Dispose()
        {
            lease.Dispose();
        }
    }
}
