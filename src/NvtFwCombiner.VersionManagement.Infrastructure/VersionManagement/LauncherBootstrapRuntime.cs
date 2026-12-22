using Nvt.Core.Launcher.Transport;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;
using CoreRuntime = Nvt.Core.Launcher.Transport.LauncherBootstrapRuntime;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Public host seam used only by the immutable Bootstrap executable; the runtime itself is Core's.</summary>
public static class LauncherBootstrapRuntime
{
    internal const int MaximumReadyLineCharacters = 4096;

    /// <summary>Launcher exit code preserving an unconfirmed nested-process cleanup journal.</summary>
    public const int UnconfirmedTerminationExitCode = CoreRuntime.UnconfirmedTerminationExitCode;

    private static readonly CoreRuntime Runtime = new(
        Product, MaximumReadyLineCharacters, MaximumBootstrapIdentityCharacters,
        InheritedManagedProcessLifetime.JobNamePrefix, CoreExperienceDependencies.CreateBootstrapServices);

    /// <summary>Captures and authorizes Bootstrap custody before any managed-state access.</summary>
    public static ValueTask<int> RunEntryAsync(string managedRoot, string statePath, CancellationToken cancellationToken)
    {
        return Runtime.RunEntryAsync(managedRoot, statePath, cancellationToken);
    }

    /// <summary>Consumes and classifies the outer READY environment before a nested process can inherit it.</summary>
    public static LauncherReadyInheritance CaptureNestedReadyContext()
    {
        return Runtime.CaptureNestedReadyContext();
    }

    /// <summary>Reports nested app readiness only after reloading exact app and launcher identities.</summary>
    public static ValueTask<bool> ReportNestedReadyAsync(
        LauncherReadyInheritance context, string managedRoot, string statePath, CancellationToken cancellationToken)
    {
        return Runtime.ReportNestedReadyAsync(context, managedRoot, statePath, cancellationToken);
    }
}
