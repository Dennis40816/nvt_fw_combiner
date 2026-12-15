using Nvt.Core.Files;

namespace NvtFwCombiner.Infrastructure.Files;

internal static class FileSystemPathGuard
{
    internal static string ResolveExistingManifestFileUnderRoot(
        string manifestPath,
        string rootDirectory)
    {
        try
        {
            return RootedPathGuard.ResolveExistingRelativeFileUnderRoot(manifestPath, rootDirectory);
        }
        catch (FileNotFoundException error)
        {
            throw new FileNotFoundException("Bundle entry file was not found.", error.FileName);
        }
        catch (ArgumentException error) when (error.ParamName == "relativePath")
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
            throw new ArgumentException(error.Message.StartsWith("File paths must", StringComparison.Ordinal)
                ? "Bundle manifest paths must be relative and use forward slashes."
                : "Bundle manifest paths cannot contain empty, current, or parent segments.", nameof(manifestPath));
        }
        catch (Exception error) when (RegularFileGuard.BundleDiagnostic(error) is { } diagnostic)
        {
            throw diagnostic;
        }
    }
}
