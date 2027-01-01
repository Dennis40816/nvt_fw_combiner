using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Cancellation of a Customized Merge command.</summary>
public sealed class MergeCliCancellationTests
{
    /// <summary>A build canceled during script preparation is canceled, not a preparation failure.</summary>
    [Fact]
    public async Task CancellationDuringScriptPreparationStaysACancellationAsync()
    {
        using var workspace = TempWorkspace.Create();
        CompositionHostServices host = CompositionHostServices.Create(
            new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools")),
            localStateDirectory: IsolatedLocalState.CreateDirectory());
        var services = new CliCompositionServices(
            host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring,
            host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, host.CompositionExecution, host.ReadVendorOptions);
        using var cancellation = new CancellationTokenSource();
        using var output = new StringWriter();
        using var error = new StringWriter();
        string[] args = ["build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+0+4={workspace.Write("source.bin", new byte[4])}"];

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MergeCliCommandHandler.RunAsync(
            services, new CancelledPreparation(cancellation), args, output, error, cancellation.Token));

        Assert.Empty(error.ToString());
    }

    private sealed class CancelledPreparation(CancellationTokenSource cancellation) : IUserScriptRunPreparation
    {
        public async ValueTask<UserScriptRunPreparationResult> PrepareRunAsync(
            UserScriptRunPreparationRequest request, CancellationToken cancellationToken)
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
            return new UserScriptRunPreparationResult.Refused(UserScriptStoreFailure.Unavailable);
        }
    }
}
