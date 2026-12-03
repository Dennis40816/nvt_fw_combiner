using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class CliTestHarness
{
    internal static Task<CliRunResult> RunAbAsync(CompositionHostServices host, string[] args, CancellationToken cancellationToken)
    {
        return RunCompositionAsync(host, args, cancellationToken, AbMergeCliCommandHandler.RunAsync);
    }

    internal static Task<CliRunResult> RunReplaceAsync(CompositionHostServices host, string[] args, CancellationToken cancellationToken)
    {
        return RunCompositionAsync(host, args, cancellationToken, ReplaceCliCommandHandler.RunAsync);
    }

    private static async Task<CliRunResult> RunCompositionAsync(CompositionHostServices host, string[] args,
        CancellationToken cancellationToken,
        Func<CliCompositionServices, ILocalFileStore, string[], TextWriter, TextWriter, CancellationToken, Task<int>> run)
    {
        CliCompositionServices services = new(host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, host.CompositionExecution);
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = await run(services, host.LocalFiles, args, output, error, cancellationToken);
        return new(exitCode, output.ToString(), error.ToString());
    }

    /// <summary>
    /// Runs the CLI through its internal entry, which composes the production host graph (default policy and
    /// external-tool discovery); its two local-state path inputs share this call's own isolated directory.
    /// </summary>
    internal static async Task<CliRunResult> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        string localStateDirectory = IsolatedLocalState.CreateDirectory("cli");
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exitCode = await CliApplication.RunAsync(
            args,
            output,
            error,
            () => localStateDirectory,
            cancellationToken,
            Path.Combine(localStateDirectory, JsonVersionManagerStateStore.StateFileName));
        return new CliRunResult(exitCode, output.ToString(), error.ToString());
    }

}

internal sealed record CliRunResult(int ExitCode, string Output, string Error);
