using Microsoft.Win32.SafeHandles;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>Preserves NFC bundle diagnostics for regular-file checks.</summary>
internal static class RegularFileGuard
{
    internal static void RequirePath(string path)
    {
        try
        {
            Nvt.Core.Files.RegularFileGuard.RequirePath(path);
        }
        catch (Exception error) when (BundleDiagnostic(error) is { } diagnostic)
        {
            throw diagnostic;
        }
    }

    internal static void RequireOpenHandle(SafeFileHandle handle, string displayPath)
    {
        try
        {
            Nvt.Core.Files.RegularFileGuard.RequireOpenHandle(handle, displayPath);
        }
        catch (Exception error) when (BundleDiagnostic(error) is { } diagnostic)
        {
            throw diagnostic;
        }
    }

    internal static Exception? BundleDiagnostic(Exception error)
    {
        // Core 0.9.13 reports these diagnostics as ordinary IO and access exceptions.
        if (error is IOException && error.Message.StartsWith("Could not inspect file '", StringComparison.Ordinal))
        {
            return new IOException("Could not inspect bundle file" + error.Message["Could not inspect file".Length..]);
        }
        if (error is not (IOException or UnauthorizedAccessException) ||
            !error.Message.StartsWith("File '", StringComparison.Ordinal))
        {
            return null;
        }
        string message = "Bundle file" + error.Message["File".Length..];
        return error is UnauthorizedAccessException
            ? new UnauthorizedAccessException(message)
            : new IOException(message);
    }
}
