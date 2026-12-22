// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Contracts.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Runs registered external processors on staged copies and enforces their declared write ranges.</summary>
public sealed partial class StagedExternalProcessorHost : IExternalProcessor
{
    private readonly ExternalCombinerToolResolver _toolResolver;
    private readonly string _stagingRoot;
    private readonly IExternalProcessRunner _processRunner;
    private readonly ExternalRuntimeDeployment? _runtimeDeployment;
    private readonly LegacyCombinerProcessorAdapter _adapter;

    /// <summary>Creates a host with the approved Legacy Combiner protocol adapter.</summary>
    public StagedExternalProcessorHost(
        ExternalCombinerToolRegistry registry,
        string toolRoot,
        string stagingRoot,
        IExternalProcessRunner processRunner,
        IEnumerable<ExternalCombinerInvocationProfile> invocationProfiles)
        : this(
            registry,
            toolRoot,
            stagingRoot,
            processRunner,
            new LegacyCombinerProcessorAdapter(invocationProfiles),
            null)
    {
    }

    internal StagedExternalProcessorHost(
        ExternalCombinerToolRegistry registry,
        string toolRoot,
        string stagingRoot,
        IExternalProcessRunner processRunner,
        LegacyCombinerProcessorAdapter adapter,
        ExternalRuntimeDeployment? runtimeDeployment)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingRoot);
        ArgumentNullException.ThrowIfNull(processRunner);

        _toolResolver = new ExternalCombinerToolResolver(registry, toolRoot);
        _stagingRoot = Path.GetFullPath(stagingRoot);
        _processRunner = processRunner;
        _runtimeDeployment = runtimeDeployment;
        _adapter = adapter;
    }

    /// <inheritdoc />
    public async ValueTask<ExternalProcessorResult> TransformAsync(
        ExternalProcessorRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        CompositionIssue? requestIssue = _adapter.ValidateRequest(request);
        if (requestIssue is not null)
        {
            return ExternalProcessorResult.Failed([requestIssue]);
        }

        if (!_toolResolver.TryResolve(
                request.ToolBindingId,
                out ExternalCombinerToolManifest? manifest,
                out string? executablePath,
                out CompositionIssue? toolIssue,
                cancellationToken))
        {
            return ExternalProcessorResult.Failed([toolIssue!]);
        }

        string runDirectory = Path.GetFullPath(Path.Combine(_stagingRoot, request.RunId));
        if (!ExternalCombinerToolResolver.IsInsideDirectory(_stagingRoot, runDirectory))
        {
            return Fail(
                "external-tool.staging.path-escape",
                "External processor staging directory escapes the approved staging root.");
        }

        if (!_adapter.TryPrepare(runDirectory, request, manifest!, out StagedExternalProcessorInvocation? invocation, out CompositionIssue? issue))
        {
            return ExternalProcessorResult.Failed([issue!]);
        }

        if (!HasConfinedLayout(runDirectory, invocation!))
        {
            return Fail(
                "external-tool.staging.path-escape",
                "External processor staging directory escapes the approved staging root.");
        }

        using ExternalRuntimeDeploymentResult? deployment = _runtimeDeployment is null
            ? null
            : await _runtimeDeployment.PrepareAsync(executablePath!, manifest!.Sha256, cancellationToken).ConfigureAwait(false);
        if (deployment?.Issue is { } deploymentIssue)
        {
            return ExternalProcessorResult.Failed([deploymentIssue]);
        }

        Session session = new(
            _processRunner,
            request,
            manifest!,
            invocation!,
            runDirectory,
            deployment?.ExecutablePath ?? executablePath!);
        return await ExecuteStagedAsync(session, cancellationToken).ConfigureAwait(false);
    }

    private static async ValueTask<ExternalProcessorResult> ExecuteStagedAsync(
        Session session,
        CancellationToken cancellationToken)
    {
        try
        {
            using ExternalStagingDirectory? staging = ExternalStagingDirectory.TryAcquire(session.RunDirectory);
            if (staging is null)
            {
                return Fail("external-tool.staging.exists", "External processor staging directory already exists.");
            }

            foreach (string directory in session.Invocation.Directories)
            {
                _ = Directory.CreateDirectory(Path.Combine(session.RunDirectory, directory));
            }

            await File.WriteAllBytesAsync(session.InputPath, session.Request.InputBytes, cancellationToken).ConfigureAwait(false);
            CompositionIssue? executionIssue = await LegacyCombinerProcessorAdapter.ExecuteAsync(session, cancellationToken).ConfigureAwait(false);
            return executionIssue is not null
                ? ExternalProcessorResult.Failed([executionIssue], session.ExecutedCommands)
                : await ImportOutputAsync(session, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalProcessCleanupCapacityException exception)
        {
            return Fail(ExternalProcessCleanupText.CapacityIssueCode, ExternalProcessCleanupText.CapacityMessage(exception), session.ExceptionCommands);
        }
        catch (ExternalProcessStartFailedException exception)
        {
            return Fail(ExternalProcessCleanupText.StartFailedIssueCode, ExternalProcessCleanupText.StartFailedMessage(exception), session.ExceptionCommands);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Fail(
                "external-tool.staging.io-failed",
                $"External processor staging failed ({exception.GetType().Name}).",
                session.ExceptionCommands);
        }
    }

    private static async ValueTask<ExternalProcessorResult> ImportOutputAsync(
        Session session,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(session.OutputPath))
        {
            return Fail("external-tool.output.missing", LegacyCombinerProcessorAdapter.DescribeMissingOutput(session.Invocation), session.ExecutedCommands);
        }

        byte[] outputBytes = await File.ReadAllBytesAsync(session.OutputPath, cancellationToken).ConfigureAwait(false);
        if (outputBytes.LongLength != session.Request.InputBytes.Length)
        {
            return Fail(
                ExternalToolIssueCodes.OutputLengthChanged,
                "External processor changed the firmware image length.",
                session.ExecutedCommands);
        }

        IReadOnlyList<ByteRange> changedRanges = StagedOutputDiff.FindChangedRanges(session.Request.InputBytes.Span, outputBytes);
        ChangedRangeVerdict verdict = new ChangedRangePolicy(session.Request.AllowedWriteRanges).Evaluate(changedRanges);
        return verdict.IsAllowed
            ? ExternalProcessorResult.Success(outputBytes, changedRanges, session.ExecutedCommands)
            : Fail(
                "external-tool.write-range.violation",
                LegacyCombinerProcessorAdapter.DescribeWriteViolation(session.Invocation, verdict),
                session.ExecutedCommands);
    }

    private static ExternalProcessorResult Fail(
        string code,
        string message,
        IReadOnlyList<ExternalProcessInvocation>? executedCommands = null)
    {
        return ExternalProcessorResult.Failed([new CompositionIssue(code, message)], executedCommands ?? []);
    }

    private static bool HasConfinedLayout(string runDirectory, StagedExternalProcessorInvocation invocation)
    {
        return invocation.Directories.Append(invocation.InputRelativePath).Append(invocation.OutputRelativePath)
            .All(path => !Path.IsPathRooted(path) &&
                ExternalCombinerToolResolver.IsInsideDirectory(runDirectory, Path.GetFullPath(Path.Combine(runDirectory, path))));
    }
}
