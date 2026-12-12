// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Runs one approved script on staged copies and returns its audited result to the sequence.</summary>
public sealed class UserScriptRunner : IUserScriptHost
{
    private readonly string _stagingRoot;
    private readonly IExternalProcessRunner _processRunner;
    private readonly UserScriptProcessorAdapter _adapter;

    /// <summary>Uses the configured interpreters and the supplied staging root and process runner.</summary>
    public UserScriptRunner(
        string stagingRoot,
        IExternalProcessRunner processRunner,
        UserScriptInterpreterSettings settings,
        TimeProvider? timeProvider = null)
        : this(stagingRoot, processRunner, new UserScriptProcessorAdapter(
            settings ?? throw new ArgumentNullException(nameof(settings)),
            UserScriptInterpreterResolver.Production,
            timeProvider ?? TimeProvider.System))
    {
    }

    internal UserScriptRunner(
        string stagingRoot,
        IExternalProcessRunner processRunner,
        UserScriptProcessorAdapter userScriptAdapter)
    {
        _stagingRoot = ProtectedPathGuard.CombineFullPath(".", stagingRoot);
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _adapter = userScriptAdapter;
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptOutcome> RunUserScriptAsync(
        UserScriptRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            UserScriptOutcome? admission = _adapter.Admit(request);
            if (admission is not null)
            {
                return admission;
            }

            ResolvedUserScriptInterpreter? interpreter = _adapter.Resolve(request.Language);
            if (interpreter is null)
            {
                return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.MissingInterpreter,
                    "The selected interpreter could not be found. Configure its executable path in settings.");
            }

            string runDirectory = FileSystemPathGuard.ResolveFileNameUnderRoot(request.RunId, _stagingRoot);

            using ExternalStagingDirectory? staging = ExternalStagingDirectory.TryAcquire(runDirectory);
            if (staging is null)
            {
                return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.StagingUnavailable,
                    "The staging directory already exists.");
            }

            using StagedArtifactFileLease artifacts = new(staging);
            await UserScriptProcessorAdapter.PrepareAsync(request, runDirectory, artifacts, cancellationToken).ConfigureAwait(false);
            return await ExecuteUserScriptAsync(request, interpreter, runDirectory, artifacts, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalProcessStartFailedException exception)
        {
            UserScriptFailureReason reason = exception.InnerException is Win32Exception { NativeErrorCode: 2 or 3 }
                ? UserScriptFailureReason.MissingInterpreter
                : UserScriptFailureReason.ProcessUnavailable;
            return UserScriptOutcome.Unusable(request.Script, reason,
                ExternalProcessCleanupText.StartFailedMessage(exception));
        }
        catch (ExternalProcessCleanupCapacityException exception)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.ProcessUnavailable,
                ExternalProcessCleanupText.CapacityMessage(exception));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.StagingUnavailable,
                $"User-script staging failed ({exception.GetType().Name}).");
        }
    }

    private async ValueTask<UserScriptOutcome> ExecuteUserScriptAsync(
        UserScriptRequest request,
        ResolvedUserScriptInterpreter interpreter,
        string runDirectory,
        StagedArtifactFileLease artifacts,
        CancellationToken cancellationToken)
    {
        UserScriptProcessObservation version = await RunUserProcessAsync(
            request, interpreter, runDirectory, interpreter.VersionArguments(), cancellationToken).ConfigureAwait(false);
        if (version.Result.UserScriptFailure is { } reason)
        {
            return UserScriptOutcome.Unusable(request.Script, reason,
                "Interpreter version probe failed." + ExternalProcessCleanupText.Suffix(version.Result),
                CreateUserScriptAudit(request, version, null));
        }

        string versionText = version.Result.StandardOutput.Trim();
        if (string.IsNullOrWhiteSpace(versionText))
        {
            versionText = version.Result.StandardError.Trim();
        }

        versionText = versionText.Length > 256 ? versionText[..256] : versionText;
        if (versionText.Length == 0)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.ProcessUnavailable,
                "Interpreter version probe returned no version.");
        }

        string scriptPath = Path.Combine(runDirectory, "script", request.Script.Name);
        UserScriptProcessorAdapter.RejectLink(Path.Combine(runDirectory, "script"));
        UserScriptProcessorAdapter.RejectLink(scriptPath);
        if (!await artifacts.ProtectAsync(scriptPath, request.ScriptBytes, cancellationToken).ConfigureAwait(false))
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.IdentityMismatch,
                "The staged script changed before execution.");
        }

        UserScriptProcessObservation execution = await RunUserProcessAsync(
            request, interpreter, runDirectory, interpreter.ScriptArguments(scriptPath), cancellationToken, artifacts).ConfigureAwait(false);
        UserScriptExecutionAudit audit = CreateUserScriptAudit(request, execution, versionText);
        return execution.Result.UserScriptFailure is { } failureReason
            ? UserScriptOutcome.Unusable(request.Script, failureReason,
                "User script did not complete successfully." + ExternalProcessCleanupText.Suffix(execution.Result), audit)
            : await ImportUserScriptOutputAsync(request, runDirectory, audit, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<UserScriptProcessObservation> RunUserProcessAsync(
        UserScriptRequest request,
        ResolvedUserScriptInterpreter interpreter,
        string runDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        StagedArtifactFileLease? artifacts = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ExternalProcessStartInfo command = new(interpreter.ExecutablePath, runDirectory, arguments,
            TimeSpan.FromSeconds(request.TimeoutSeconds), UserScriptEnvironment.Create(request.Language, runDirectory))
        {
            LaunchCustody = artifacts?.Transfer(),
        };
        TimeProvider clock = _adapter.TimeProvider;
        long started = clock.GetTimestamp();
        try
        {
            ExternalProcessResult result = await _processRunner.RunAsync(command, cancellationToken).ConfigureAwait(false);
            return new(command, result, clock.GetElapsedTime(started));
        }
        finally
        {
            // A runner that accepts custody releases it after actual exit, including detached cleanup.
            command.TakeLaunchCustody()?.Dispose();
        }
    }

    private static UserScriptExecutionAudit CreateUserScriptAudit(
        UserScriptRequest request, UserScriptProcessObservation execution, string? version)
    {
        byte[] errorBytes = Encoding.UTF8.GetBytes(execution.Result.StandardError);
        int start = Math.Max(0, errorBytes.Length - UserScriptLimits.MaximumStandardErrorBytes);
        while (start < errorBytes.Length && (errorBytes[start] & 0xC0) == 0x80)
        {
            start++;
        }

        return new(request.Script, request.Phase, request.StepNumber, request.Parameters.Clone(),
            execution.Command.ToExecutedCommand(), version, execution.Result.ExitCode,
            execution.Duration, Encoding.UTF8.GetString(errorBytes.AsSpan(start)),
            CanonicalSha256.Compute(request.WorkBytes.Span), null);
    }

    private sealed record UserScriptProcessObservation(
        ExternalProcessStartInfo Command, ExternalProcessResult Result, TimeSpan Duration);

    private static async ValueTask<UserScriptOutcome> ImportUserScriptOutputAsync(
        UserScriptRequest request,
        string runDirectory,
        UserScriptExecutionAudit audit,
        CancellationToken cancellationToken)
    {
        byte[] output;
        try
        {
            UserScriptProcessorAdapter.RejectLink(runDirectory);
            string workPath = Path.Combine(runDirectory, "work.bin");
            UserScriptProcessorAdapter.RejectLink(workPath);
            RegularFileGuard.RequirePath(workPath);
            await using FileStream stream = new(workPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
            RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, workPath);
            if (stream.Length > int.MaxValue)
            {
                throw new IOException("work.bin is too large to import into a managed image.");
            }

            output = new byte[(int)stream.Length];
            await stream.ReadExactlyAsync(output, cancellationToken).ConfigureAwait(false);
            if (stream.Length != output.Length)
            {
                throw new IOException("work.bin changed while being imported.");
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.UnreadableOutput,
                $"work.bin could not be imported ({exception.GetType().Name}).", audit);
        }

        audit = audit with { AfterSha256 = CanonicalSha256.Compute(output) };
        UserScriptWarning[] warnings;
        string[] notes;
        try
        {
            (warnings, notes) = await UserScriptProcessorAdapter.ReadResultAsync(runDirectory, request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.UnreadableResult,
                $"result.json could not be admitted ({exception.GetType().Name}).", audit);
        }

        List<string> changedInputs = [];
        foreach (UserScriptInput input in request.Inputs)
        {
            if (!await UserScriptInputMatchesAsync(runDirectory, input, cancellationToken).ConfigureAwait(false))
            {
                changedInputs.Add(input.Slot);
            }
        }

        IReadOnlyList<ByteRange> changed = StagedOutputDiff.FindChangedRanges(request.WorkBytes.Span, output);
        ByteRange[] writable = [.. request.Writable.Select(range => ByteRange.FromStartEndExclusive(range.Start, range.End))];
        UserScriptMutationAudit mutation = new(request.OutputLength,
            Array.AsReadOnly(changed.Select(ToWorkRange).ToArray()),
            Array.AsReadOnly(changed.SelectMany(range => range.Subtract(writable)).Select(ToWorkRange).ToArray()),
            changedInputs.AsReadOnly());
        return UserScriptOutcome.FromAudit(output, mutation, audit, warnings, notes);
    }

    private static async ValueTask<bool> UserScriptInputMatchesAsync(
        string runDirectory, UserScriptInput input, CancellationToken cancellationToken)
    {
        try
        {
            UserScriptProcessorAdapter.RejectLink(Path.Combine(runDirectory, "inputs"));
            string path = Path.Combine(runDirectory, "inputs", input.Slot + ".bin");
            UserScriptProcessorAdapter.RejectLink(path);
            RegularFileGuard.RequirePath(path);
            return await StagedArtifactFileVerifier.MatchesAsync(path, input.Bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Missing, replaced and unreadable input copies are equally ignored; originals remain owned snapshots.
            return false;
        }
    }

    private static UserScriptRange ToWorkRange(ByteRange range)
    {
        return new("work", range.Start, range.EndExclusive);
    }
}
