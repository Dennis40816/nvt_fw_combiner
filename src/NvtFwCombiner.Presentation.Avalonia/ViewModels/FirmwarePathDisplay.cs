namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Formats local firmware paths consistently for display without changing the selected artifact path.</summary>
internal static class FirmwarePathDisplay
{
    internal static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    internal static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            path = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            // Keep the selected text when no absolute path is available.
        }
        return path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
    }

    internal static bool AreSame(string first, string second)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(first);
        ArgumentException.ThrowIfNullOrWhiteSpace(second);
        return PathComparer.Equals(Normalize(first), Normalize(second));
    }
}
