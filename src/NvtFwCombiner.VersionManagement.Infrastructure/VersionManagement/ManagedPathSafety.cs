using NvtFwCombiner.Contracts.VersionManagement;
using NvtFwCombiner.Platform.Files;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal static class ManagedPathSafety
{
    internal static bool IsSafeRelativePayloadPath(string path)
    {
        return ManagedRelativePathRules.IsSafeFilePath(path);
    }

    internal static StringComparer PathComparer => WindowsNoFollowPath.PathComparer;
}
