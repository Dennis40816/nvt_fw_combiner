using Nvt.Core.Launcher.Contracts;
using NvtFwCombiner.Platform.Files;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal static class ManagedPathSafety
{
    internal static bool IsSafeRelativePayloadPath(string path)
    {
        return ContractValidation.IsSafeRelativePath(path);
    }

    internal static StringComparer PathComparer => WindowsNoFollowPath.PathComparer;
}
