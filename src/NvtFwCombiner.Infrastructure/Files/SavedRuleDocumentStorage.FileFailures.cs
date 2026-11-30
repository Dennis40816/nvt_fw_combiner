using System.ComponentModel;
using System.Text;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Files;

public sealed partial class SavedRuleDocumentStorage
{
    private static bool IsFileFailure(Exception exception)
    {
        return exception is IOException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException or OperationCanceledException;
    }

    internal static SavedRuleFileStatus ClassifyFileFailure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception switch
        {
            OperationCanceledException => SavedRuleFileStatus.Canceled,
            UnsafeRulePathException => SavedRuleFileStatus.UnsafePath,
            PlatformNotSupportedException => SavedRuleFileStatus.Unavailable,
            PathTooLongException => SavedRuleFileStatus.PathTooLong,
            DirectoryNotFoundException => SavedRuleFileStatus.DirectoryMissing,
            FileNotFoundException => SavedRuleFileStatus.NotFound,
            UnauthorizedAccessException => SavedRuleFileStatus.AccessDenied,
            DecoderFallbackException or EncoderFallbackException => SavedRuleFileStatus.InvalidEncoding,
            ArgumentException or NotSupportedException => SavedRuleFileStatus.InvalidPath,
            IOException io => ClassifyNativeFailure(io),
            _ => SavedRuleFileStatus.IoFailure,
        };
    }

    private static SavedRuleFileStatus ClassifyNativeFailure(IOException exception)
    {
        int native = exception.InnerException is Win32Exception error ? error.NativeErrorCode : exception.HResult & 0xFFFF;
        return native switch
        {
            28 when !OperatingSystem.IsWindows() => SavedRuleFileStatus.DiskFull,
            36 or 63 when !OperatingSystem.IsWindows() => SavedRuleFileStatus.PathTooLong,
            2 when !OperatingSystem.IsWindows() => SavedRuleFileStatus.DirectoryMissing,
            13 when !OperatingSystem.IsWindows() => SavedRuleFileStatus.AccessDenied,
            39 or 112 when OperatingSystem.IsWindows() => SavedRuleFileStatus.DiskFull,
            5 or 32 when OperatingSystem.IsWindows() => SavedRuleFileStatus.AccessDenied,
            206 when OperatingSystem.IsWindows() => SavedRuleFileStatus.PathTooLong,
            2 or 3 when OperatingSystem.IsWindows() => SavedRuleFileStatus.DirectoryMissing,
            4395 when OperatingSystem.IsWindows() => SavedRuleFileStatus.UnsafePath,
            _ => SavedRuleFileStatus.IoFailure,
        };
    }
}
