// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Contracts.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

public sealed partial class StagedExternalProcessorHost
{
    /// <summary>One sequential invocation's host-owned staging and audit custody; never shared between runs.</summary>
    internal sealed class Session(
        IExternalProcessRunner processRunner,
        ExternalProcessorRequest request,
        ExternalCombinerToolManifest manifest,
        StagedExternalProcessorInvocation invocation,
        string runDirectory,
        string executablePath)
    {
        internal ExternalProcessorRequest Request { get; } = request;

        internal ExternalCombinerToolManifest Manifest { get; } = manifest;

        internal StagedExternalProcessorInvocation Invocation { get; } = invocation;

        internal string RunDirectory { get; } = runDirectory;

        internal string InputPath => Path.Combine(RunDirectory, Invocation.InputRelativePath);

        internal string OutputPath => Path.Combine(RunDirectory, Invocation.OutputRelativePath);

        // Mutated only by the sequential host execution flow for this session.
        internal List<ExternalProcessInvocation> ExecutedCommands { get; } = [];

        internal IReadOnlyList<ExternalProcessInvocation> ExceptionCommands =>
            Invocation.ReportsCommandsOnException ? ExecutedCommands : [];

        internal async ValueTask<CompositionIssue?> RunAsync(
            IReadOnlyList<string> arguments,
            string? commandId,
            CancellationToken cancellationToken)
        {
            ExternalProcessStartInfo startInfo = new(
                executablePath,
                RunDirectory,
                arguments,
                TimeSpan.FromSeconds(Manifest.TimeoutSeconds));
            ExternalProcessResult result = await processRunner.RunAsync(startInfo, cancellationToken).ConfigureAwait(false);
            ExecutedCommands.Add(startInfo.ToExecutedCommand());
            string subject = commandId is null ? "External processor" : $"External processor command '{commandId}'";
            if (result.TimedOut)
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.ProcessTimeout,
                    subject + " timed out." + ExternalProcessCleanupText.Suffix(result));
            }

            if (result.ExitCode != 0)
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.ProcessFailed,
                    LegacyCombinerProcessorAdapter.DescribeProcessFailure(commandId, result) + ExternalProcessCleanupText.Suffix(result));
            }

            // No adapter may read or normalize staged results while cleanup is incomplete.
            return result.Cleanup == ExternalProcessCleanup.Complete
                ? null
                : new CompositionIssue(
                    ExternalProcessCleanupText.IssueCode,
                    subject + " exited, but " + ExternalProcessCleanupText.Describe(result.Cleanup));
        }
    }
}
