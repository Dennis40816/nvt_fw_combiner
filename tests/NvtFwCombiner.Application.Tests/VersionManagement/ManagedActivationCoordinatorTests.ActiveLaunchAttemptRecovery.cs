using ManagedActivationCoordinator = Nvt.Core.Launcher.Coordination.ManagedActivationCoordinator;
using ManagedLauncherOutcome = Nvt.Core.Launcher.Coordination.ManagedLauncherOutcome;
using ManagedLauncherResult = Nvt.Core.Launcher.Coordination.ManagedLauncherResult;
using ManagedProcessLifetimeStatus = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeStatus;
using ManagedProcessStartOutcome = Nvt.Core.Launcher.Coordination.ManagedProcessStartOutcome;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

public sealed partial class ManagedActivationCoordinatorTests
{
    /// <summary>An active lifetime blocks overlap, then authoritative exit permits one later start.</summary>
    [Fact]
    public async Task ActiveTerminationUnconfirmedBlocksSecondRunThenRecoversAfterExit()
    {
        var store = new FakeStateStore(State());
        var process = new FakeProcess(
            ManagedProcessStartOutcome.TerminationUnconfirmed,
            ManagedProcessStartOutcome.Ready);
        process.LifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Active);
        process.LifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Unavailable);
        process.LifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);

        ManagedLauncherResult first = await new ManagedActivationCoordinator(
            "managed", store, new HealthyRepository(), process, TimeSpan.FromSeconds(1))
            .RunAsync(TestContext.Current.CancellationToken);
        ManagedLauncherResult second = await new ManagedActivationCoordinator(
            "managed", store, new HealthyRepository(), process, TimeSpan.FromSeconds(1))
            .RunAsync(TestContext.Current.CancellationToken);
        ManagedLauncherResult unreadable = await new ManagedActivationCoordinator(
            "managed", store, new HealthyRepository(), process, TimeSpan.FromSeconds(1))
            .RunAsync(TestContext.Current.CancellationToken);
        ManagedLauncherResult recovered = await new ManagedActivationCoordinator(
            "managed", store, new HealthyRepository(), process, TimeSpan.FromSeconds(1))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherOutcome.TerminationUnconfirmed, first.Outcome);
        Assert.Equal(ManagedLauncherOutcome.TerminationUnconfirmed, second.Outcome);
        Assert.Equal(ManagedLauncherOutcome.TerminationUnconfirmed, unreadable.Outcome);
        Assert.Equal(ManagedLauncherOutcome.Ready, recovered.Outcome);
        Assert.Equal(["0.10.5", "0.10.5"], process.Starts);
        Assert.Null(store.State.PendingActivation);
    }

    /// <summary>A confirmed active-launch failure clears its guard so a later invocation can recover.</summary>
    [Fact]
    public async Task ActiveConfirmedFailureClearsGuardAndAllowsLaterReadyStart()
    {
        var store = new FakeStateStore(State());
        var process = new FakeProcess(ManagedProcessStartOutcome.StartFailed, ManagedProcessStartOutcome.Ready);
        var coordinator = new ManagedActivationCoordinator(
            "managed", store, new HealthyRepository(), process, TimeSpan.FromSeconds(1));

        ManagedLauncherResult first = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        ManagedLauncherResult second = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherOutcome.StartFailed, first.Outcome);
        Assert.Equal(ManagedLauncherOutcome.Ready, second.Outcome);
        Assert.Equal(["0.10.5", "0.10.5"], process.Starts);
        Assert.Null(store.State.PendingActivation);
    }
}
