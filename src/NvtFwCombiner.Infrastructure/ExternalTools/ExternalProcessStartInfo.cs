using System.Collections.ObjectModel;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Process launch request prepared by infrastructure from an approved manifest or script.</summary>
public sealed class ExternalProcessStartInfo
{
    private IDisposable? _launchCustody;

    internal IDisposable? LaunchCustody
    {
        init => _launchCustody = value;
    }

    internal IDisposable? TakeLaunchCustody()
    {
        return Interlocked.Exchange(ref _launchCustody, null);
    }

    /// <summary>Creates a process launch request with an argument list, not a shell command line.</summary>
    public ExternalProcessStartInfo(
        string executablePath,
        string workingDirectory,
        IEnumerable<string> arguments,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        ArgumentNullException.ThrowIfNull(arguments);
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Timeout must be positive.");
        }

        ExecutablePath = executablePath;
        WorkingDirectory = workingDirectory;
        Arguments = (string[])[.. arguments];
        Timeout = timeout;
        EnvironmentOverride = environment is null ? null : new ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(environment,
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal));
    }

    /// <summary>Resolved executable path after manifest SHA-256 verification.</summary>
    public string ExecutablePath { get; }

    /// <summary>Private staging directory used as process working directory.</summary>
    public string WorkingDirectory { get; }

    /// <summary>Expanded arguments passed through ProcessStartInfo.ArgumentList.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Creates immutable audit evidence for this exact executable, working directory, and argument list.</summary>
    public ExternalProcessInvocation ToExecutedCommand()
    {
        return new ExternalProcessInvocation(ExecutablePath, WorkingDirectory, Arguments);
    }

    /// <summary>Maximum process execution time.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>Complete child environment snapshot; null preserves inherited environment for existing callers.</summary>
    public IReadOnlyDictionary<string, string>? EnvironmentOverride { get; }
}
