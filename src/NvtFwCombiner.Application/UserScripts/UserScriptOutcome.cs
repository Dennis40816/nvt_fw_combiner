// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Terminal protocol disposition; approval-required has not executed any process.</summary>
public enum UserScriptOutcomeKind
{
    /// <summary>The staged output can be adopted, subject to its warnings.</summary>
    Usable,
    /// <summary>No output can be adopted.</summary>
    Unusable,
    /// <summary>The exact script hash requires explicit user approval.</summary>
    ApprovalRequired,
}

/// <summary>Stable reasons an invocation cannot supply a usable output.</summary>
public enum UserScriptFailureReason
{
    /// <summary>The host has no user-script protocol configuration.</summary>
    NotConfigured,
    /// <summary>The staged source differs from the declared SHA-256.</summary>
    IdentityMismatch,
    /// <summary>The requested interpreter is unavailable.</summary>
    MissingInterpreter,
    /// <summary>The process exceeded its admitted timeout.</summary>
    Timeout,
    /// <summary>The process returned a non-zero exit code.</summary>
    NonZeroExit,
    /// <summary>The runner could not confirm cleanup.</summary>
    CleanupIncomplete,
    /// <summary>The runner could not start a process.</summary>
    ProcessUnavailable,
    /// <summary>The work output is absent, linked or unreadable.</summary>
    UnreadableOutput,
    /// <summary>An optional result.json is linked, too large, malformed or unreadable.</summary>
    UnreadableResult,
    /// <summary>Private staging could not be acquired, prepared or protected through interpreter execution.</summary>
    StagingUnavailable,
    /// <summary>The selected language or source extension is unsupported.</summary>
    UnsupportedScript,
    /// <summary>The staged output changes existing work bytes outside the declared write ranges.</summary>
    OutputMutationNotAllowed,
}

/// <summary>Warning classification owned by the Application protocol.</summary>
public enum UserScriptWarningCode
{
    /// <summary>Admitted script-authored message.</summary>
    Script,
    /// <summary>The host observed writes beyond the declared writable union.</summary>
    OutsideWriteRange,
    /// <summary>The host observed a work.bin length change.</summary>
    LengthChanged,
    /// <summary>The host observed an altered input copy and ignored it.</summary>
    InputCopyChanged,
}

/// <summary>A warning optionally attached to one region or a checked half-open range.</summary>
public sealed record UserScriptWarning(
    UserScriptWarningCode Code,
    string Message,
    string? Region = null,
    UserScriptRange? Range = null);

/// <summary>Host-observed mutation facts; no ranges from result.json enter this audit.</summary>
public sealed record UserScriptMutationAudit(
    long OriginalLength,
    IReadOnlyList<UserScriptRange> ChangedRanges,
    IReadOnlyList<UserScriptRange> OutsideWriteRanges,
    IReadOnlyList<string> ChangedInputSlots)
{
    /// <summary>Host-observed imported length, retained even when the output is refused.</summary>
    public long? ResultLength { get; init; }
}

/// <summary>Execution evidence. Interpreter version is null until a version probe supplies a verified observation.</summary>
public sealed record UserScriptExecutionAudit(
    UserScriptIdentity Script,
    UserScriptPhase Phase,
    int StepNumber,
    JsonElement Parameters,
    ExternalProcessInvocation Command,
    string? InterpreterVersion,
    int ExitCode,
    TimeSpan Duration,
    string StandardErrorTail,
    string BeforeSha256,
    string? AfterSha256);

/// <summary>One terminal result. Only usable results carry output; failures never carry partial firmware.</summary>
public sealed class UserScriptOutcome
{
    private UserScriptOutcome(
        UserScriptOutcomeKind kind,
        UserScriptIdentity script,
        UserScriptFailureReason? failureReason,
        string? detail,
        ReadOnlyMemory<byte> output,
        IReadOnlyList<UserScriptWarning> warnings,
        IReadOnlyList<string> notes,
        UserScriptMutationAudit? mutation,
        UserScriptExecutionAudit? execution,
        UserScriptStoreFailure? storeFailure = null)
    {
        Kind = kind;
        Script = script;
        FailureReason = failureReason;
        Detail = detail;
        OutputBytes = output.ToArray();
        Warnings = Array.AsReadOnly(warnings.ToArray());
        Notes = Array.AsReadOnly(notes.ToArray());
        Mutation = mutation is null ? null : mutation with
        {
            ChangedRanges = Array.AsReadOnly(mutation.ChangedRanges.ToArray()),
            OutsideWriteRanges = Array.AsReadOnly(mutation.OutsideWriteRanges.ToArray()),
            ChangedInputSlots = Array.AsReadOnly(mutation.ChangedInputSlots.ToArray()),
        };
        Execution = execution is null ? null : execution with { Parameters = execution.Parameters.Clone() };
        StoreFailure = storeFailure;
    }

    /// <summary>Terminal disposition.</summary>
    public UserScriptOutcomeKind Kind { get; }
    /// <summary>Exact script identity, including on an approval-required outcome.</summary>
    public UserScriptIdentity Script { get; }
    /// <summary>Stable failure category, present only on unusable outcomes.</summary>
    public UserScriptFailureReason? FailureReason { get; }
    /// <summary>Typed settings refusal observed before launching an invocation.</summary>
    public UserScriptStoreFailure? StoreFailure { get; }
    /// <summary>Diagnostic explanation for a failed invocation.</summary>
    public string? Detail { get; }
    /// <summary>Owned usable bytes; empty on unusable or approval-required outcomes.</summary>
    public ReadOnlyMemory<byte> OutputBytes { get; }
    /// <summary>Application-owned warnings, including host-observed mutation warnings.</summary>
    public IReadOnlyList<UserScriptWarning> Warnings { get; }
    /// <summary>Script-authored report-only notes.</summary>
    public IReadOnlyList<string> Notes { get; }
    /// <summary>Independent host audit, including an imported output that was refused.</summary>
    public UserScriptMutationAudit? Mutation { get; }
    /// <summary>Process evidence, when a process completed.</summary>
    public UserScriptExecutionAudit? Execution { get; }

    /// <summary>Returns an unexecuted approval request for this content hash.</summary>
    public static UserScriptOutcome RequireApproval(UserScriptIdentity script)
    {
        return new(UserScriptOutcomeKind.ApprovalRequired, script, null, null, ReadOnlyMemory<byte>.Empty, [], [], null, null);
    }

    /// <summary>Returns an unusable outcome without exposing partial output bytes.</summary>
    public static UserScriptOutcome Unusable(
        UserScriptIdentity script,
        UserScriptFailureReason reason,
        string detail,
        UserScriptExecutionAudit? execution = null,
        UserScriptStoreFailure? storeFailure = null)
    {
        return new(UserScriptOutcomeKind.Unusable, script, reason, detail, ReadOnlyMemory<byte>.Empty, [], [], null, execution, storeFailure);
    }

    /// <summary>Refuses outside writes within the common length while retaining all host facts and length warnings.</summary>
    public static UserScriptOutcome FromAudit(
        ReadOnlyMemory<byte> output,
        UserScriptMutationAudit mutation,
        UserScriptExecutionAudit execution,
        IReadOnlyList<UserScriptWarning> scriptWarnings,
        IReadOnlyList<string> notes)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentNullException.ThrowIfNull(scriptWarnings);
        ArgumentNullException.ThrowIfNull(notes);
        mutation = mutation with { ResultLength = output.Length };
        List<UserScriptWarning> warnings = [.. scriptWarnings];
        if (output.Length != mutation.OriginalLength)
        {
            warnings.Add(new(UserScriptWarningCode.LengthChanged,
                $"work.bin length changed from {mutation.OriginalLength} to {output.Length} bytes."));
        }

        warnings.AddRange(mutation.OutsideWriteRanges.Select(range => new UserScriptWarning(
            UserScriptWarningCode.OutsideWriteRange,
            $"Script changed work bytes [{range.Start}, {range.End}) outside the declared writable ranges.",
            Range: range)));
        warnings.AddRange(mutation.ChangedInputSlots.Select(slot => new UserScriptWarning(
            UserScriptWarningCode.InputCopyChanged, $"Script changed input copy '{slot}'; these changes were ignored.")));
        // Resize tails keep their existing warning-only behavior in every phase.
        long sharedLength = Math.Min(mutation.OriginalLength, output.Length);
        return mutation.OutsideWriteRanges.Any(range => range.Start < sharedLength)
            ? new(UserScriptOutcomeKind.Unusable, execution.Script, UserScriptFailureReason.OutputMutationNotAllowed,
                "Script output changes existing work bytes outside the declared write ranges.",
                ReadOnlyMemory<byte>.Empty, warnings, notes, mutation, execution)
            : new(UserScriptOutcomeKind.Usable, execution.Script, null, null, output, warnings, notes, mutation, execution);
    }
}
