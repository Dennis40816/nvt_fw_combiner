// Copyright (c) 2026. All rights reserved.

using System.ComponentModel;
using System.Text;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

public sealed partial class StagedExternalProcessorHost : IUserScriptHost
{
    private readonly UserScriptProcessorAdapter? _userScriptAdapter;
    private readonly IUserScriptInterpreterSettingsRepository? _userScriptSettings;

    /// <summary>Creates an explicitly selected user-script host with fixed interpreter settings.</summary>
    public StagedExternalProcessorHost(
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

    internal StagedExternalProcessorHost(
        string stagingRoot,
        IExternalProcessRunner processRunner,
        IUserScriptInterpreterSettingsRepository settings)
        : this(stagingRoot, processRunner, new UserScriptInterpreterSettings())
    {
        _userScriptSettings = settings;
    }

    internal StagedExternalProcessorHost(
        string stagingRoot,
        IExternalProcessRunner processRunner,
        UserScriptProcessorAdapter userScriptAdapter)
        : this(new ExternalCombinerToolRegistry([]), stagingRoot, stagingRoot, processRunner, [], null)
    {
        _userScriptAdapter = userScriptAdapter;
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptOutcome> RunUserScriptAsync(
        UserScriptRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        UserScriptProcessorAdapter? adapter = _userScriptAdapter;
        if (_userScriptSettings is not null)
        {
            UserScriptInterpreterSettingsResult settings = await _userScriptSettings
                .ReadInterpreterSettingsAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (settings is not UserScriptInterpreterSettingsResult.Ready ready)
            {
                return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.NotConfigured,
                    "The interpreter settings could not be read.");
            }
            if (request.ExpectedSettingsRevision is { } revision && ready.Revision != revision)
            {
                return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.NotConfigured,
                    "The interpreter settings revision changed after confirmation.",
                    storeFailure: UserScriptStoreFailure.StaleRevision);
            }
            adapter = new(ready.Settings, UserScriptInterpreterResolver.Production, TimeProvider.System);
        }
        if (adapter is null)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.NotConfigured,
                "The user-script protocol was not selected for this host.");
        }

        try
        {
            UserScriptOutcome? admission = adapter.Admit(request);
            if (admission is not null)
            {
                return admission;
            }

            ResolvedUserScriptInterpreter? interpreter = adapter.Resolve(request.Language);
            if (interpreter is null)
            {
                return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.MissingInterpreter,
                    "The selected interpreter could not be found. Configure its executable path in settings.");
            }

            string runDirectory = Path.GetFullPath(Path.Combine(_stagingRoot, request.RunId));
            if (!ExternalCombinerToolResolver.IsInsideDirectory(_stagingRoot, runDirectory))
            {
                return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.StagingUnavailable,
                    "The run directory escapes the staging root.");
            }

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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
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
        UserScriptFailureReason? versionFailure = UserProcessFailure(version.Result);
        if (versionFailure is { } reason)
        {
            return UserScriptOutcome.Unusable(request.Script, reason,
                "Interpreter version probe failed." + ExternalProcessCleanupText.Suffix(version.Result),
                CreateUserScriptAudit(request, version, null, null));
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
        UserScriptExecutionAudit audit = CreateUserScriptAudit(request, execution, versionText, null);
        UserScriptFailureReason? failure = UserProcessFailure(execution.Result);
        return failure is { } failureReason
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
        TimeProvider clock = _userScriptAdapter!.TimeProvider;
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

    private static UserScriptFailureReason? UserProcessFailure(ExternalProcessResult result)
    {
        return result switch
        {
            { TimedOut: true } => UserScriptFailureReason.Timeout,
            { ExitCode: not 0 } => UserScriptFailureReason.NonZeroExit,
            { Cleanup: not ExternalProcessCleanup.Complete } => UserScriptFailureReason.CleanupIncomplete,
            _ => null,
        };
    }

    private static UserScriptExecutionAudit CreateUserScriptAudit(
        UserScriptRequest request, UserScriptProcessObservation execution, string? version, string? afterHash)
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
            UserScriptProcessorAdapter.Hash(request.WorkBytes.Span), afterHash);
    }

    private sealed record UserScriptProcessObservation(
        ExternalProcessStartInfo Command, ExternalProcessResult Result, TimeSpan Duration);
}
