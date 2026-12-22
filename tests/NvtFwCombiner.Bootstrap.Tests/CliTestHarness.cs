using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class CliTestHarness
{
    /// <summary>Runs the parity selection with the CLI's isolated state and actual Build handlers.</summary>
    internal static async Task<CliRunResult> RunFixedEntryAsync(
        CompositionHostServices host, CliChoiceRecordingExecution execution, FixedEntryCase selection,
        string parent, bool includeA, string reportPath, CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Slot, string Path)> inputs = selection.Inputs;
        string[] topology = selection.Number is null ? [] : ["--ab-topology", selection.Number];
        string[] options = selection.Workflow switch
        {
            ExperienceIds.StandardMerge => ["--dp", inputs[0].Path, "--tp", inputs[1].Path],
            ExperienceIds.AbMerge => ["--dp-ab", inputs[0].Path, "--tp-a", inputs[1].Path, "--tp-b", inputs[2].Path,
                .. topology],
            ExperienceIds.GeneralMerge when selection.Mapping is { } m =>
                ["--size", $"0x{m.Size:X}", "--fill", $"0x{m.Fill:X2}",
                 "--mapping", $"0x{m.Source:X}+0x{m.Target:X}+0x{m.Length:X}={inputs[0].Path}"],
            ExperienceIds.CtrlRamReplace => ["--ic-num", selection.Number!, "--base", inputs[0].Path,
                "--ctrlram", $"{inputs[1].Slot}={inputs[1].Path}"],
            _ => throw new ArgumentOutOfRangeException(nameof(selection)),
        };
        string[] additional = includeA ? ["--include-a-flashcode"] : [];
        string[] arguments = ["build", "--profile", selection.Ic, .. options, .. additional,
            "--bundle-parent", parent, "--report", reportPath];
        return await RunAsync(host, selection.Workflow, arguments, cancellationToken, execution);
    }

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
        ICompositionExecution? execution = null)
    {
        CliCompositionServices services = new(host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, execution ?? host.CompositionExecution, host.ReadVendorOptions);
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = workflow switch
        {
            ExperienceIds.StandardMerge => await CliApplication.RunStandardMergeAsync(services, host.LocalFiles, args, output, error, cancellationToken),
            ExperienceIds.AbMerge => await AbMergeCliCommandHandler.RunAsync(services, host.LocalFiles, args, output, error, cancellationToken),
            ExperienceIds.GeneralMerge => await MergeCliCommandHandler.RunAsync(services, host.UserScriptRunPreparation, args, output, error, cancellationToken),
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
