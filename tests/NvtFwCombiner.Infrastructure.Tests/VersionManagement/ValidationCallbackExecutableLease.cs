using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Runs a test mutation immediately before the borrowed repository lease validates custody.</summary>
internal sealed class ValidationCallbackExecutableLease(IManagedExecutableLaunchLease source, Action beforeValidation)
    : IManagedExecutableLaunchLease
{
    public string ExecutablePath => source.ExecutablePath;
    public string WorkingDirectory => source.WorkingDirectory;

    public bool TryValidateForStart()
    {
        beforeValidation();
        return source.TryValidateForStart();
    }

    public void Dispose() { }
}
