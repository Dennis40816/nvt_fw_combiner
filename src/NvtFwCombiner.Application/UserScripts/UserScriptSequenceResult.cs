// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Stable terminal sequence codes, independent of report text.</summary>
public enum UserScriptSequenceCode
{
    /// <summary>All applicable stages completed.</summary>
    Complete,
    /// <summary>All missing applicable hashes are returned before the first process starts.</summary>
    ApprovalRequired,
    /// <summary>The library could not verify one of the referenced sources.</summary>
    LibraryFailure,
    /// <summary>A staged script could not produce usable output.</summary>
    ScriptFailed,
    /// <summary>The existing mapping stage refused output.</summary>
    MappingFailed,
    /// <summary>Cancellation stopped the sequence; no output is returned.</summary>
    Cancelled,
    /// <summary>A built-in request attempted to attach local scripts.</summary>
    BuiltInScriptsForbidden,
    /// <summary>The stage builder changed an admitted invocation's identity, order or byte snapshot.</summary>
    InvalidStageRequest,
}

/// <summary>Per-script audit disposition, including every skipped or inapplicable global.</summary>
public enum UserScriptSequenceDisposition
{
    /// <summary>The sequence stopped before this script started.</summary>
    NotStarted,
    /// <summary>The script returned a usable result.</summary>
    Ran,
    /// <summary>The script could not return usable output.</summary>
    Failed,
    /// <summary>The rule explicitly skipped this global script.</summary>
    SkippedByRule,
    /// <summary>Global scripts do not apply to built-in rules.</summary>
    NotApplicable,
    /// <summary>The active invocation observed cancellation.</summary>
    Cancelled,
}

/// <summary>Immutable per-script projection of host facts; it never calculates mutation ranges.</summary>
public sealed class UserScriptSequenceAudit
{
    internal UserScriptSequenceAudit(UserScriptSequenceStep step, UserScriptPhase phase, int stepNumber,
        UserScriptSequenceDisposition disposition, UserScriptOutcome? outcome = null)
    {
        Script = step.Script;
        InputSlot = step.InputSlot;
        Phase = phase;
        StepNumber = stepNumber;
        Disposition = disposition;
        Parameters = step.Parameters.Clone();
        UserScriptExecutionAudit? execution = outcome?.Execution;
        InterpreterPath = execution?.Command.ExecutablePath;
        InterpreterArguments = Array.AsReadOnly(execution?.Command.Arguments.ToArray() ?? []);
        InterpreterVersion = execution?.InterpreterVersion;
        ExitCode = execution?.ExitCode;
        Duration = execution?.Duration;
        BeforeSha256 = execution?.BeforeSha256;
        AfterSha256 = execution?.AfterSha256;
        OriginalLength = outcome?.Mutation?.OriginalLength;
        ResultLength = outcome?.Mutation?.ResultLength;
        ChangedRanges = Array.AsReadOnly(outcome?.Mutation?.ChangedRanges.ToArray() ?? []);
        OutsideWriteRanges = Array.AsReadOnly(outcome?.Mutation?.OutsideWriteRanges.ToArray() ?? []);
        ChangedInputSlots = Array.AsReadOnly(outcome?.Mutation?.ChangedInputSlots.ToArray() ?? []);
        Warnings = Array.AsReadOnly(outcome?.Warnings.ToArray() ?? []);
        Notes = Array.AsReadOnly(outcome?.Notes.ToArray() ?? []);
        FailureReason = outcome?.FailureReason;
        Detail = outcome?.Detail;
        HostOutcomeKind = outcome?.Kind;
        StandardErrorTail = execution?.StandardErrorTail;
    }

    /// <summary>Exact imported name and hash.</summary>
    public UserScriptIdentity Script { get; }
    /// <summary>The selected pre input slot; null for post/global scripts.</summary>
    public string? InputSlot { get; }
    /// <summary>Pre, post or global placement.</summary>
    public UserScriptPhase Phase { get; }
    /// <summary>Zero-based number across the complete sequence.</summary>
    public int StepNumber { get; }
    /// <summary>Execution, skip or applicability observation.</summary>
    public UserScriptSequenceDisposition Disposition { get; }
    /// <summary>Owned parameters.</summary>
    public JsonElement Parameters { get; }
    /// <summary>Host-resolved interpreter path, null when no process evidence exists.</summary>
    public string? InterpreterPath { get; }
    /// <summary>Exact interpreter arguments.</summary>
    public IReadOnlyList<string> InterpreterArguments { get; }
    /// <summary>Observed interpreter version.</summary>
    public string? InterpreterVersion { get; }
    /// <summary>Observed process exit code.</summary>
    public int? ExitCode { get; }
    /// <summary>Host duration from its injected TimeProvider.</summary>
    public TimeSpan? Duration { get; }
    /// <summary>SHA-256 of work.bin before the invocation.</summary>
    public string? BeforeSha256 { get; }
    /// <summary>SHA-256 of imported work.bin, including refused staged bytes.</summary>
    public string? AfterSha256 { get; }
    /// <summary>Host-observed work length before execution.</summary>
    public long? OriginalLength { get; }
    /// <summary>Imported work length after execution, including refused staged bytes.</summary>
    public long? ResultLength { get; }
    /// <summary>Length delta, absent when no imported mutation audit exists.</summary>
    public long? LengthChange => ResultLength - OriginalLength;
    /// <summary>Exact host-computed work changes in half-open named address spaces.</summary>
    public IReadOnlyList<UserScriptRange> ChangedRanges { get; }
    /// <summary>Exact host-computed changes outside the declared writable union.</summary>
    public IReadOnlyList<UserScriptRange> OutsideWriteRanges { get; }
    /// <summary>Changed input copies that were ignored.</summary>
    public IReadOnlyList<string> ChangedInputSlots { get; }
    /// <summary>Script and host warnings.</summary>
    public IReadOnlyList<UserScriptWarning> Warnings { get; }
    /// <summary>Script report-only notes.</summary>
    public IReadOnlyList<string> Notes { get; }
    /// <summary>Typed staged-host failure.</summary>
    public UserScriptFailureReason? FailureReason { get; }
    /// <summary>The host's explanation for a failed invocation, when available.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Detail { get; }
    /// <summary>Host disposition, including a refusal of the invocation request.</summary>
    public UserScriptOutcomeKind? HostOutcomeKind { get; }
    /// <summary>Bounded stderr evidence.</summary>
    public string? StandardErrorTail { get; }
}

/// <summary>Terminal sequence snapshot; only Complete carries output bytes.</summary>
public sealed class UserScriptSequenceResult
{
    internal UserScriptSequenceResult(UserScriptSequenceCode code, ReadOnlyMemory<byte> output,
        IEnumerable<UserScriptSequenceAudit> audit, IEnumerable<string>? missingHashes = null,
        UserScriptStoreFailure? storeFailure = null, string? mappingFailureCode = null,
        UserScriptIdentity? failedScript = null)
    {
        Code = code;
        OutputBytes = code == UserScriptSequenceCode.Complete ? output.ToArray() : ReadOnlyMemory<byte>.Empty;
        Audit = Array.AsReadOnly(audit.ToArray());
        MissingApprovalHashes = Array.AsReadOnly(missingHashes?.ToArray() ?? []);
        StoreFailure = storeFailure;
        MappingFailureCode = mappingFailureCode;
        FailedScript = failedScript;
    }

    /// <summary>Stable terminal code.</summary>
    public UserScriptSequenceCode Code { get; }
    /// <summary>Owned final bytes on Complete; empty for every other code.</summary>
    public ReadOnlyMemory<byte> OutputBytes { get; }
    /// <summary>Owned audit entries, including skips, completed steps and the failing step.</summary>
    public IReadOnlyList<UserScriptSequenceAudit> Audit { get; }
    /// <summary>All unique missing hashes in first-use order.</summary>
    public IReadOnlyList<string> MissingApprovalHashes { get; }
    /// <summary>Typed library failure.</summary>
    public UserScriptStoreFailure? StoreFailure { get; }
    /// <summary>Stable mapping-stage failure, if supplied.</summary>
    public string? MappingFailureCode { get; }
    /// <summary>The exact source identity that refused aggregate preparation.</summary>
    public UserScriptIdentity? FailedScript { get; }
}
