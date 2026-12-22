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
            "using Nvt.Core.Launcher.Setup;",
            "public interface IManagedFirstInstallationExperience",
            "IProgress<ManagedFirstInstallationProgress>? progress");
        AssertContainsAll(
            setup,
            "S.ManagedFirstInstallationExperience _experience",
            "_experience.PrepareAsync(",
            "_experience.InstallAndLaunchAsync(",
            "return _experience.InstallAndLaunchAsync(plan, progress, cancellationToken)");
        AssertContainsAll(
            materializer,
            "_materializer.MaterializeAsync(",
            "payload, candidate, seed, progress, cancellationToken)",
            "CoreExperienceDependencies.CreateSeedStore");
        string dependencies = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs");
        AssertContainsAll(dependencies, "new JsonVersionManagerStateStore(path, allowUnboundSeedTemplate: true)");
        AssertDoesNotContainAny(ReadProductionSources(),
            "enum FreshInstallationCandidateIssue", "record FreshInstallationCandidateIdentity",
            "record FreshInstallationCandidate", "record FreshInstallationCandidateResult",
            "interface IFreshInstallationCandidateSource", "enum ManagedFirstInstallationMaterializationIssue",
            "enum ManagedFirstInstallationTransactionIssue", "interface IManagedPromotedFirstInstallation",
            "record ManagedFirstInstallationMaterializationResult", "enum ManagedFirstInstallationProgressStage",
            "record struct ManagedFirstInstallationProgress", "interface IManagedFirstInstallationRootMaterializer",
            "enum ManagedFirstInstallationOutcome", "class ManagedFirstInstallationPlan",
            "record ManagedFirstInstallationPlanResult", "enum ManagedFirstInstallationLaunchStage",
            "enum ManagedFirstInstallationLaunchIssue", "record ManagedFirstInstallationLaunchFailure",
            "record ManagedFirstInstallationResult");
        Assert.False(File.Exists(Path.Combine(Root.FullName,
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.FirstInstallation.cs")));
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
