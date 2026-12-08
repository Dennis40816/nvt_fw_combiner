// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.RuleRun;

/// <summary>A declared built-in binding or an opaque Saved Rule file reference.</summary>
public abstract record RuleReference
{
    private RuleReference() { }

    /// <summary>Names an IC binding and explicitly supplied selector facts.</summary>
    public sealed record BuiltIn(string Name, string IcId,
        ImmutableDictionary<string, RuleValue> Selectors) : RuleReference;

    /// <summary>Names a v1 rule file; only the adapter may open it.</summary>
    public sealed record SavedFile(string Path) : RuleReference;
}

/// <summary>Retains scalar kind; boolean true, integer 1 and string 1 are distinct.</summary>
public abstract record RuleValue
{
    private RuleValue() { }
    /// <summary>A literal string value.</summary>
    public sealed record Text(string Value) : RuleValue;
    /// <summary>A boolean value.</summary>
    public sealed record Flag(bool Value) : RuleValue;
    /// <summary>An integer value.</summary>
    public sealed record Number(long Value) : RuleValue;
}

/// <summary>Destination interpretation is explicit and never guessed from a filename extension.</summary>
public abstract record RuleOutputTarget
{
    private RuleOutputTarget() { }
    /// <summary>An automatic filename under the supplied directory.</summary>
    public sealed record Directory(string Path) : RuleOutputTarget;
    /// <summary>One explicit output file.</summary>
    public sealed record File(string Path) : RuleOutputTarget;
}

/// <summary>One immutable run request shared by CLI and future GUI callers.</summary>
public sealed record RuleRunRequest(
    RuleReference Rule,
    ImmutableDictionary<string, string> Inputs,
    ImmutableDictionary<string, RuleValue> Options,
    RuleOutputTarget? Output = null,
    string? OutputName = null,
    string? ReportPath = null,
    ImmutableHashSet<string>? Confirmations = null,
    bool ConfirmAll = false)
{
    /// <summary>Exact-hash consent scoped to this run; general confirmation never grants script execution.</summary>
    public ImmutableHashSet<string> AllowedScriptHashes { get; init; } = [];

    /// <summary>Captured vendor selection; null preserves the original output and plan.</summary>
    public VendorFooterIntent? FooterIntent { get; init; }
}

/// <summary>A stable confirmation identity with its affected subject.</summary>
public sealed record RuleRunConfirmation(string Code, string Subject)
{
    /// <summary>Exact script digest when script consent is needed, otherwise absent.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sha256 { get; init; }

    internal static ImmutableArray<RuleRunConfirmation> ForScripts(IEnumerable<UserScriptIdentity> scripts)
    {
        return [.. scripts.Distinct().Select(static script => new RuleRunConfirmation("rule.script.approval-required", script.Name)
        { Sha256 = script.Sha256 })];
    }
}

/// <summary>Prepared audit evidence; publication is represented only by the final receipt.</summary>
public sealed record RuleRunReport(
    string RuleId,
    long Generation,
    string PlanFingerprint,
    string OutputName,
    ImmutableArray<CompositionIssue> Checks,
    ImmutableArray<MutationRecord> Mutations,
    DateTimeOffset StartedAtUtc,
    CompositionRunReport? PreparedBuiltInReport = null)
{
    /// <summary>Path-free identities of the exact immutable bound input snapshots.</summary>
    public ImmutableArray<RuleRunInputSummary> Inputs { get; init; } = [];

    /// <summary>Unchanged typed user-check causes and named source/output locations.</summary>
    public ImmutableArray<CompositionIssueReference> CheckEvidence { get; init; } = [];

    /// <summary>Automatic-name provenance prepared before publication.</summary>
    public OutputNamingSummary? Naming { get; init; }
    /// <summary>Absent for a run without scripts; includes every global skip when applicable.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RuleRunScriptAudit? UserScripts { get; init; }
}

/// <summary>Host evidence retained without reclassifying mutations or changing the output name.</summary>
public sealed record RuleRunScriptAudit(ImmutableArray<UserScriptSequenceAudit> Steps)
{
    /// <summary>True only when an applicable user script actually returned usable bytes.</summary>
    public bool ProcessedByUserScript => Steps.Any(static step => step.Disposition == UserScriptSequenceDisposition.Ran);
}

/// <summary>One rule slot's complete accepted content identity.</summary>
public sealed record RuleRunInputSummary(string SlotId, long Length, string Sha256);

/// <summary>Closed terminal outcomes; callers must not classify exception messages.</summary>
public abstract record RuleRunResult
{
    private RuleRunResult() { }
    /// <summary>All checks passed and one atomic publication returned its receipt.</summary>
    public sealed record Completed(RuleRunReport Report, CompositionOutputCommitReceipt Receipt) : RuleRunResult;
    /// <summary>A known unsupported or inadmissible fact prevented execution/publication.</summary>
    public sealed record Blocked(string Code, string Subject) : RuleRunResult;
    /// <summary>Every outstanding confirmation, collected before execution.</summary>
    public sealed record ConfirmationRequired(ImmutableArray<RuleRunConfirmation> Confirmations) : RuleRunResult;
    /// <summary>A stage failed without publishing output.</summary>
    public sealed record Failed(string Code, string Subject) : RuleRunResult
    {
        /// <summary>Completed and failing script evidence, with no partial output.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public RuleRunScriptAudit? UserScripts { get; init; }

        /// <summary>Canonical exclusive merge conflict facts, preserved without reclassification.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExclusiveMergeOverlapDiagnostic? ExclusiveMergeOverlap { get; init; }

        /// <summary>Arguments for Code; conflict ranges and slot identities stay in the typed payload.</summary>
        [JsonIgnore]
        public IReadOnlyDictionary<string, string> MessageArguments =>
            ExclusiveMergeOverlap?.MessageArguments ?? ImmutableDictionary<string, string>.Empty;

        /// <summary>Exact library refusal, when script preparation failed.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public UserScriptStoreFailure? StoreFailure { get; init; }
    }
    /// <summary>The run was cancelled or superseded before publication.</summary>
    public sealed record Cancelled(string Code = "rule.run.cancelled") : RuleRunResult
    {
        /// <summary>Script evidence collected before cancellation; never contains partial output.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public RuleRunScriptAudit? UserScripts { get; init; }
    }
}

/// <summary>The single rule-neutral run entry point; no production root registers it yet.</summary>
public interface IRuleRunService
{
    /// <summary>Runs a rule against immutable bound inputs and publishes only the final accepted output.</summary>
    ValueTask<RuleRunResult> RunAsync(RuleRunRequest request, CancellationToken cancellationToken);
}
