// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Contracts.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Compatibility selection for the two existing public processor entry points.</summary>
internal enum LegacyCombinerInvocationMode
{
    Automatic,
    Manifest,
    CompiledPostbuild,
}

/// <summary>Legacy argv, BIN projection and result interpretation; never admits transformed bytes.</summary>
internal sealed partial class LegacyCombinerProcessorAdapter
{
    private const string WorkFileName = "work.bin";
    private const string OutputFileName = "output.bin";
    private const string BinDirectoryName = "BIN";
    private const string OutputDirectoryName = "output";
    private const string MapFileName = "map.txt";
    private const int LegacyMaximumArgumentPathLength = 259;

    private readonly LegacyCombinerInvocationMode _mode;
    private readonly Dictionary<string, ExternalCombinerInvocationProfile> _invocationsByProcessorId;

    internal LegacyCombinerProcessorAdapter(
        IEnumerable<ExternalCombinerInvocationProfile> invocationProfiles,
        LegacyCombinerInvocationMode mode = LegacyCombinerInvocationMode.Automatic)
    {
        ArgumentNullException.ThrowIfNull(invocationProfiles);
        _mode = mode;
        _invocationsByProcessorId = CreateInvocationIndex(invocationProfiles);
    }

    internal CompositionIssue? ValidateRequest(ExternalProcessorRequest request)
    {
        ExternalProcessorProtocolPlan? plan = request.ProtocolPlan;
        return _mode == LegacyCombinerInvocationMode.Manifest ||
            (_mode == LegacyCombinerInvocationMode.Automatic && plan is null) ||
            StringComparer.Ordinal.Equals(plan?.ProtocolId, LegacyCombinerPostbuildPlanCompiler.ProtocolId)
            ? null
            : _mode == LegacyCombinerInvocationMode.Automatic
            ? new CompositionIssue(
                ExternalToolIssueCodes.ProcessorProtocolUnsupported,
                $"No external-processor adapter is registered for compiled protocol '{plan!.ProtocolId}'.")
            : new CompositionIssue(
                ExternalToolIssueCodes.LegacyCompiledPlanMissing,
                "Legacy combiner execution requires the exact compiled protocol plan.");
    }

    // Feature: NfcHeaderIntegrity
    internal bool TryPrepare(
        string runDirectory,
        ExternalProcessorRequest request,
        ExternalCombinerToolManifest manifest,
        out StagedExternalProcessorInvocation? invocation,
        out CompositionIssue? issue)
    {
        if (_mode != LegacyCombinerInvocationMode.Manifest && request.ProtocolPlan is { } plan)
        {
            string firmware = Path.Combine(OutputDirectoryName, plan.TargetFileName);
            string firmwarePath = Path.Combine(runDirectory, firmware);
            string binDirectory = Path.Combine(runDirectory, BinDirectoryName);
            List<(ExternalProcessorProtocolCommand Command, string[] Arguments)> commands = [];
            foreach (ExternalProcessorProtocolCommand command in plan.Commands)
            {
                string[] arguments = ResolveProtocolArguments(command, firmwarePath, binDirectory);
                foreach (string argument in arguments)
                {
                    if (Path.IsPathFullyQualified(argument) && argument.Length > LegacyMaximumArgumentPathLength)
                    {
                        invocation = null;
                        issue = new CompositionIssue(
                            ExternalToolIssueCodes.ArgumentPathTooLong,
                            $"Legacy combiner command '{command.CommandId}' has an argument path of {argument.Length} characters; the maximum is {LegacyMaximumArgumentPathLength}.");
                        return false;
                    }
                }

                commands.Add((command, arguments));
            }

            invocation = new StagedExternalProcessorInvocation(
                firmware,
                firmware,
                [OutputDirectoryName, BinDirectoryName],
                commands,
                ExecutePostbuildAsync,
                "External processor did not leave the staged firmware file.",
                static verdict => $"External processor changed bytes outside declared write ranges: {FormatRanges(verdict.ViolatingRanges)}.",
                ReportsCommandsOnException: true);
            issue = null;
            return true;
        }

        if (!TryResolveInvocation(request, manifest, out ExternalCombinerInvocationProfile resolved, out issue))
        {
            invocation = null;
            return false;
        }

        invocation = new StagedExternalProcessorInvocation(
            WorkFileName,
            string.Equals(resolved.InputMode, "input-output-file", StringComparison.Ordinal) ? OutputFileName : WorkFileName,
            [],
            [],
            (session, token) => ExecuteManifestAsync(session, resolved, token),
            "External processor did not produce the expected output file.",
            static _ => "External processor changed bytes outside declared write ranges.",
            ReportsCommandsOnException: false);
        return true;
    }

    internal static string DescribeProcessFailure(string? commandId, ExternalProcessResult result)
    {
        return commandId is null
            ? $"External processor exited with code {result.ExitCode}. {FormatProcessOutput(result)}"
            : $"External processor command '{commandId}' exited with code {result.ExitCode}. {FormatProcessOutput(result)}";
    }

    private static async ValueTask<CompositionIssue?> VerifyArtifactAsync(
        string path, ExternalProcessorStagedArtifact artifact, ExternalProcessorProtocolBlock? block,
        CancellationToken cancellationToken)
    {
        const string Code = ExternalToolIssueCodes.StagedArtifactModified;
        return !File.Exists(path)
            ? new CompositionIssue(Code, block is null
                ? $"External processor removed staging artifact '{artifact.ArtifactId}'."
                : $"External processor removed staged artifact file '{block.SourceFileName}'.", block?.BlockId)
            : await StagedArtifactFileVerifier.MatchesAsync(path, artifact.Bytes, cancellationToken).ConfigureAwait(false)
                ? null
                : new CompositionIssue(Code, block is null
                    ? $"External processor modified staging artifact '{artifact.ArtifactId}'."
                    : $"External processor modified immutable staged artifact '{artifact.ArtifactId}'.", block?.BlockId);
    }
}

/// <summary>
/// Staging layout for one run, plus everything that differs between the manifest template and the preflighted
/// postbuild commands. TryPrepare chooses the form once; no later step asks which one it is.
/// </summary>
internal sealed record StagedExternalProcessorInvocation(
    string InputRelativePath,
    string OutputRelativePath,
    IReadOnlyList<string> Directories,
    IReadOnlyList<(ExternalProcessorProtocolCommand Command, string[] Arguments)> Commands,
    Func<StagedExternalProcessorHost.Session, CancellationToken, ValueTask<CompositionIssue?>> ExecuteAsync,
    string MissingOutputMessage,
    Func<ChangedRangeVerdict, string> DescribeWriteViolation,
    bool ReportsCommandsOnException);
