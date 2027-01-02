using Nvt.Core.Launcher.Setup;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>Prepares and executes first installation through the shared setup owner.</summary>
public interface IManagedFirstInstallationExperience
{
    /// <summary>Prepares the immutable user-reviewed plan.</summary>
    ValueTask<ManagedFirstInstallationPlanResult> PrepareAsync(
        string managedRoot, CancellationToken cancellationToken);

    /// <summary>Revalidates and executes the exact prepared plan.</summary>
    ValueTask<ManagedFirstInstallationResult> InstallAndLaunchAsync(
        ManagedFirstInstallationPlan plan, CancellationToken cancellationToken,
        IProgress<ManagedFirstInstallationProgress>? progress = null);
}

/// <summary>Stable executable names in the managed installation.</summary>
public static class ManagedInstallationFileNames
{
    /// <summary>The immutable Root Bootstrap in the managed root.</summary>
    public const string BootstrapFileName = "NvtFwCombiner.Bootstrap.exe";
}
