using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>One verified parent-directory authority held through atomic promotion.</summary>
internal interface IAtomicFileWriteScope : IDisposable
{
    ValueTask WriteAsync(
        ReadOnlyMemory<byte> documentBytes,
        CancellationToken cancellationToken);

    ValueTask WriteAsync(
        ReadOnlyMemory<byte> documentBytes,
        LocalFileWriteMode mode,
        CancellationToken cancellationToken);

    ValueTask WriteAsync(
        ReadOnlyMemory<byte> documentBytes,
        LocalFileWriteMode mode,
        Func<CancellationToken, ValueTask> beforeReplace,
        CancellationToken cancellationToken);
}

internal static class AtomicFileWriteScope
{
    internal const string TemporarySuffix = ".tmp";
    internal const string LeaseSuffix = ".lease";

    // The sibling files a scope creates beside one destination. A stopped process can leave them behind.
    internal static string SiblingName(string destinationName, string suffix)
    {
        return $".{destinationName}.{Guid.NewGuid():N}{suffix}";
    }

    internal static string? SiblingDestination(string fileName)
    {
        string? suffix = fileName.EndsWith(TemporarySuffix, StringComparison.Ordinal) ? TemporarySuffix
            : fileName.EndsWith(LeaseSuffix, StringComparison.Ordinal) ? LeaseSuffix : null;
        if (suffix is null || fileName.Length <= suffix.Length || fileName[0] != '.')
        {
            return null;
        }

        string stem = fileName[1..^suffix.Length];
        int separator = stem.LastIndexOf('.');
        return separator > 0 && Guid.TryParseExact(stem[(separator + 1)..], "N", out _) ? stem[..separator] : null;
    }

    internal static IAtomicFileWriteScope Open(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        return OperatingSystem.IsWindows()
            ? WindowsAtomicFileWriteScope.Open(destinationPath)
            : OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
                ? UnixAtomicFileWriteScope.Open(destinationPath)
                : throw new PlatformNotSupportedException(
                    "Saved Rule atomic writes require Windows, Linux, or macOS filesystem primitives.");
    }
}
