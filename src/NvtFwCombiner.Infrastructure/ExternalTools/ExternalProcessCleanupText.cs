// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Shared fail-closed issue text for staged processors that consume a runner cleanup fact.</summary>
internal static class ExternalProcessCleanupText
{
    internal static ExternalProcessInvocation ToExecutedCommand(this ExternalProcessStartInfo command)
    {
        return new ExternalProcessInvocation(command.ExecutablePath, command.WorkingDirectory, command.Arguments);
    }

    internal static UserScriptFailureReason? UserScriptFailure(this ExternalProcessResult result)
    {
        return result switch
        {
            { TimedOut: true } => UserScriptFailureReason.Timeout,
            { ExitCode: not 0 } => UserScriptFailureReason.NonZeroExit,
            { Cleanup: not ExternalProcessCleanup.Complete } => UserScriptFailureReason.CleanupIncomplete,
            _ => null,
        };
    }

    internal static string InterpreterVersion(this ExternalProcessResult result)
    {
        return string.IsNullOrWhiteSpace(result.StandardOutput) ? result.StandardError.Trim() : result.StandardOutput.Trim();
    }

    /// <summary>Issue code when the tool exited with code 0 but its cleanup was observed incomplete.</summary>
    internal const string IssueCode = "external-tool.process.cleanup-incomplete";

    /// <summary>Issue code when the runner refuses a new run because its invocation capacity is full.</summary>
    internal const string CapacityIssueCode = "external-tool.process.cleanup-capacity";

    /// <summary>Issue code when the operating system refuses to start the approved external process.</summary>
    internal const string StartFailedIssueCode = "external-tool.process.start-failed";

    /// <summary>
    /// Message for a capacity refusal: the invocations that are running or still cleaning up fill the capacity. It
    /// keeps the restart guidance and states no count, since only the refusal itself is certain.
    /// </summary>
    internal static string CapacityMessage(ExternalProcessCleanupCapacityException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return "The external processor could not start because external-tool runs that are still running or still " +
            "cleaning up have filled the available capacity. Restart the application and try again.";
    }

    /// <summary>
    /// Message for an operating-system start failure: names only the underlying OS exception type, matching the
    /// other staged-processor failure messages, since raw OS text is not guaranteed to be stable or deterministic.
    /// </summary>
    internal static string StartFailedMessage(ExternalProcessStartFailedException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        string reason = exception.InnerException?.GetType().Name ?? nameof(Exception);
        return $"External processor could not be started ({reason}).";
    }

    /// <summary>Returns a sentence fragment that describes only the observed incomplete cleanup.</summary>
    internal static string Describe(ExternalProcessCleanup cleanup)
    {
        return cleanup switch
        {
            ExternalProcessCleanup.TerminationUnconfirmed =>
                "its termination or exit was not confirmed within the cleanup deadline.",
            ExternalProcessCleanup.OutputStreamHeldOpen =>
                "a redirected output stream did not reach its end within the allowed drain period.",
            ExternalProcessCleanup.OutputReadFailed =>
                "a redirected output stream could not be read to its end.",
            ExternalProcessCleanup.Complete or _ =>
                throw new ArgumentOutOfRangeException(nameof(cleanup), cleanup, "Cleanup is complete."),
        };
    }

    /// <summary>Returns an empty suffix for complete cleanup, otherwise one explanatory sentence.</summary>
    internal static string Suffix(ExternalProcessResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Cleanup == ExternalProcessCleanup.Complete
            ? string.Empty
            : " In addition, " + Describe(result.Cleanup);
    }
}
