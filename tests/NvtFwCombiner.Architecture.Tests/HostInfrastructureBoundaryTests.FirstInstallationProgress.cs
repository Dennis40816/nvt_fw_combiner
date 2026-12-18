namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Feature-scoped HostInfrastructureBoundaryTests repository checks.</summary>
public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>First-install progress remains one actual-work projection rather than an estimate.</summary>
    [Fact]
    public void FirstInstallationProgressUsesTheExistingMeasuredPathAndOneUiProjection()
    {
        string contract = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedFirstInstallationContracts.cs");
        string setup = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedFirstInstallationExperience.cs");
        string materializer = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs");
        string launcher = ReadText(
            "src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml.cs");
        string launcherXaml = ReadText(
            "src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml");

        AssertContainsAll(
            contract,
            "public enum ManagedFirstInstallationProgressStage",
            "public readonly record struct ManagedFirstInstallationProgress",
            "public int? Percent =>",
            "IProgress<ManagedFirstInstallationProgress>? progress");
        AssertContainsAll(
            setup,
            "S.ManagedFirstInstallationExperience _experience",
            "_experience.PrepareAsync(",
            "_experience.InstallAndLaunchAsync(",
            "new CoreExperienceDependencies.SetupProgress(progress)");
        AssertContainsAll(
            materializer,
            "_materializer.MaterializeAsync(",
            "new CoreExperienceDependencies.SetupProgress(progress)",
            "CoreExperienceDependencies.CreateSeedStore");
        string dependencies = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs");
        AssertContainsAll(dependencies, "IProgress<S.ManagedFirstInstallationProgress>",
            "source.Report(ToNfc(value))", "new JsonVersionManagerStateStore(path, allowUnboundSeedTemplate: true)");
        AssertContainsAll(
            launcher,
            "new Progress<ManagedFirstInstallationProgress>(PresentOperationProgressSafely)",
            "private void PresentOperationProgressSafely",
            "OperationProgressBar.Value = progress.Percent ?? 0",
            "Downloading update package");
        AssertDoesNotContainAny(launcher, "DispatcherTimer", "CompletedWork *", "TotalWork.Value");
        AssertContainsAll(
            launcherXaml,
            "x:Name=\"OperationProgressPanel\"",
            "x:Name=\"OperationProgressText\"",
            "AutomationProperties.LiveSetting=\"Polite\"",
            "x:Name=\"OperationProgressBar\"");
    }
}
