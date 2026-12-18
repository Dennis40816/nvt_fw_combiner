using NvtFwCombiner.Contracts.VersionManagement;
using NvtFwCombiner.Platform.Files;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal static class ManagedPathSafety
{
    internal static bool IsSafeRelativePayloadPath(string path)
    {
        return ManagedRelativePathRules.IsSafeFilePath(path);
    }

    internal static async ValueTask<byte[]?> ReadBoundedFileAsync(
        string path,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, 1);
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            return null;
        }

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        long admittedLength = stream.Length;
        if (admittedLength is < 1 || admittedLength > maximumBytes)
        {
            return null;
        }
        byte[] bytes = new byte[checked((int)admittedLength)];
        await stream.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
        return stream.Length == admittedLength && stream.Position == admittedLength
            ? bytes
            : null;
    }

    internal static StringComparer PathComparer => WindowsNoFollowPath.PathComparer;
}
