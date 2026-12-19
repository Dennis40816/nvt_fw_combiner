using System.Diagnostics;
using NvtFwCombiner.Infrastructure.VersionManagement;
using ManagedImmutableBootstrapIdentity = Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Verifies bounded inherited Root Bootstrap authority transport.</summary>
public sealed class InheritedManagedBootstrapIdentityContextTests
{
    private static readonly ManagedImmutableBootstrapIdentity ExactIdentity = ManagedImmutableBootstrapIdentity.Create(
        CoreExperienceTranslation.Product,
        "NvtFwCombiner.Bootstrap.exe",
        12_345,
        new string('a', 64));

    /// <summary>The Core-owned startup budgets match the accepted launcher startup contract.</summary>
    [Fact]
    public void LauncherStartupBudgetsMatchTheAcceptedContract()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(250), Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator.ProgressDelay);
        Assert.Equal(TimeSpan.FromSeconds(60), Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator.StartupHangGuard);
        Assert.Equal(TimeSpan.FromMilliseconds(500), Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget);
    }

    /// <summary>The Core-owned Bootstrap executable ceiling stays at the schema maximum.</summary>
    [Fact]
    public void BootstrapExecutableCeilingMatchesTheSchemaMaximum()
    {
        Assert.Equal(200_000_000, ManagedImmutableBootstrapIdentity.MaximumExecutableBytes);
    }

    /// <summary>One exact identity is propagated and captured without loss.</summary>
    [Fact]
    public void ExactIdentityRoundTripsThroughOneBoundedProcessContext()
    {
        var startInfo = new ProcessStartInfo { UseShellExecute = false };

        CoreExperienceTranslation.BootstrapIdentityContext.Apply(startInfo, ExactIdentity);
        string serialized = Assert.IsType<string>(
            startInfo.Environment[InheritedManagedProcessLifetime.BootstrapIdentityEnvironment]);
        string? cleared = null;

        ManagedImmutableBootstrapIdentity? captured =
            CoreExperienceTranslation.BootstrapIdentityContext.CaptureAndClear(
                _ => serialized,
                (_, value) => cleared = value);

        Assert.Equal(ExactIdentity, Assert.IsType<ManagedImmutableBootstrapIdentity>(captured));
        Assert.Equal($"1|NvtFwCombiner.Bootstrap.exe|12345|{new string('a', 64)}", serialized);
        Assert.Null(cleared);
        Assert.InRange(serialized.Length, 1, 128);
    }

}
