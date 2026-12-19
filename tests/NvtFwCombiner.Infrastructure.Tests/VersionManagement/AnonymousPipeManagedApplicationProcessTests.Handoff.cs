using System.Diagnostics;
using System.Security.Cryptography;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using StableLauncherStartOutcome = Nvt.Core.Launcher.Transport.StableLauncherStartOutcome;
using StableLauncherStartResult = Nvt.Core.Launcher.Transport.StableLauncherStartResult;
using ManagedImmutableBootstrapIdentity = Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity;
using ManagedLauncherEntryCoordinator = Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class AnonymousPipeManagedApplicationProcessTests
{
    /// <summary>The legacy detached restart is unavailable without inherited exact authority.</summary>
    [Fact]
    public async Task StableLauncherHandoffWithoutExpectedIdentityFailsClosed()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));

        StableLauncherStartResult started = await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json"))
            .TryStartLauncherAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new(StableLauncherStartOutcome.HandoffFailed), started);
    }

    /// <summary>A valid PE with a different digest cannot satisfy inherited Bootstrap authority.</summary>
    [Fact]
    public async Task StableLauncherHandoffRejectsTamperedValidPortableExecutable()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        string target = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(probe, target);
        byte[] bytes = await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken);
        string actualSha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
        string wrongSha256 = (actualSha256[0] == 'a' ? "b" : "a") + actualSha256[1..];
        ManagedImmutableBootstrapIdentity wrongIdentity = ManagedImmutableBootstrapIdentity.Create(
            CoreExperienceTranslation.Product,
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            wrongSha256);
        StableLauncherHandoff handoff = new(workspace.Root, workspace.PathFor("state/version-manager.v1.json"), wrongIdentity);

        StableLauncherStartResult started = await handoff.TryStartLauncherAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new(StableLauncherStartOutcome.HandoffFailed), started);
    }

    private sealed class LauncherProcessObserver : IDisposable
    {
        private Process? _process;

        public bool ObserveExited(Process process)
        {
            Capture(process);
            return true;
        }

        public void Capture(Process process)
        {
            try
            {
                _process = Process.GetProcessById(process.Id);
            }
            catch (ArgumentException)
            {
                // The process already exited before a second handle could be opened.
            }
        }

        public async Task WaitForExitAsync()
        {
            if (_process is not null)
            {
                using CancellationTokenSource timeout = new(ManagedLauncherEntryCoordinator.StartupHangGuard);
                await _process.WaitForExitAsync(timeout.Token);
            }
        }

        public void Dispose()
        {
            _process?.Dispose();
        }
    }
}
