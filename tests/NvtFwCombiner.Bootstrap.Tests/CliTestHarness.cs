using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class CliTestHarness
{
    internal static Task<CliRunResult> RunAbAsync(CompositionHostServices host, string[] args, CancellationToken cancellationToken,
        CliChoiceRecordingExecution? execution = null)
    {
        return RunAsync(host, ExperienceIds.AbMerge, args, cancellationToken, execution);
    }

    internal static Task<CliRunResult> RunReplaceAsync(CompositionHostServices host, string[] args, CancellationToken cancellationToken,
        CliChoiceRecordingExecution? execution = null)
    {
        return RunAsync(host, ExperienceIds.CtrlRamReplace, args, cancellationToken, execution);
    }

    internal static async Task<CliRunResult> RunAsync(CompositionHostServices host, string workflow, string[] args, CancellationToken cancellationToken,
        CliChoiceRecordingExecution? execution = null)
    {
        CliCompositionServices services = new(host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, execution ?? host.CompositionExecution);
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = workflow switch
        {
            ExperienceIds.StandardMerge => await CliApplication.RunStandardMergeAsync(services, host.LocalFiles, args, output, error, cancellationToken),
            ExperienceIds.AbMerge => await AbMergeCliCommandHandler.RunAsync(services, host.LocalFiles, args, output, error, cancellationToken),
            ExperienceIds.GeneralMerge => await MergeCliCommandHandler.RunAsync(services, args, output, error, cancellationToken),
            ExperienceIds.CtrlRamReplace => await ReplaceCliCommandHandler.RunAsync(services, host.LocalFiles, args, output, error, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(workflow)),
        };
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
