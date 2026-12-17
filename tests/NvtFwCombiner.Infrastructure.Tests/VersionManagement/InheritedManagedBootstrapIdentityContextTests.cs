using System.Diagnostics;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Verifies bounded inherited Root Bootstrap authority transport.</summary>
public sealed class InheritedManagedBootstrapIdentityContextTests
{
    private static readonly ManagedImmutableBootstrapIdentity ExactIdentity = new(
        "NvtFwCombiner.Bootstrap.exe",
        12_345,
        new string('a', 64));

    /// <summary>One exact identity is propagated and captured without loss.</summary>
    [Fact]
    public void ExactIdentityRoundTripsThroughOneBoundedProcessContext()
    {
        var startInfo = new ProcessStartInfo { UseShellExecute = false };

        CoreExperienceTranslation.BootstrapIdentityContext.Apply(startInfo, CoreExperienceTranslation.ToCore(ExactIdentity));
        string serialized = Assert.IsType<string>(
            startInfo.Environment[InheritedManagedProcessLifetime.BootstrapIdentityEnvironment]);
        string? cleared = null;

        Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity? captured =
            CoreExperienceTranslation.BootstrapIdentityContext.CaptureAndClear(
                _ => serialized,
                (_, value) => cleared = value);

        Assert.Equal(ExactIdentity, CoreExperienceTranslation.ToNfc(Assert.IsType<Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity>(captured)));
        Assert.Equal($"1|NvtFwCombiner.Bootstrap.exe|12345|{new string('a', 64)}", serialized);
        Assert.Null(cleared);
        Assert.InRange(serialized.Length, 1, 128);
    }

}
