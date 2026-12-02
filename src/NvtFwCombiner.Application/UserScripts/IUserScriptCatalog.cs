// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>One verified imported version with exact-hash approval and declared rule references.</summary>
public sealed record UserScriptCatalogEntry(UserScriptIdentity Script, UserScriptLanguage Language,
    bool Approved, ImmutableArray<UserScriptRule> UsedByRules);

/// <summary>
/// Immutable library and per-run global selection. SkippedGlobals uses exact identities, not names.
/// LastRun can retain typed run audit; the dormant production settings adapter leaves it null.
/// An empty UsedByRules list does not establish that a version is unused when RuleUsageComplete is false.
/// </summary>
public sealed record UserScriptCatalogSnapshot(ImmutableArray<UserScriptCatalogEntry> Entries,
    ImmutableArray<UserScriptGlobalEntry> Globals, ImmutableHashSet<UserScriptIdentity> SkippedGlobals,
    RuleRunScriptAudit? LastRun, long Revision = 0, ImmutableArray<UserScriptInterpreter> Interpreters = default,
    bool RuleUsageComplete = false)
{
    /// <summary>Known application interpreters only; no executable paths are exposed.</summary>
    public ImmutableArray<UserScriptInterpreter> Interpreters { get; init; } = Interpreters.IsDefault ? [] : Interpreters;
}

/// <summary>Catalog query outcomes; a failed approval read cannot produce an approved catalog.</summary>
public abstract record UserScriptCatalogResult
{
    private UserScriptCatalogResult() { }
    /// <summary>Complete immutable catalog, including an intentionally empty catalog.</summary>
    public sealed record Ready(UserScriptCatalogSnapshot Snapshot) : UserScriptCatalogResult;
    /// <summary>A typed storage refusal with no partial approved rows.</summary>
    public sealed record Refused(UserScriptStoreFailure Failure,
        ImmutableArray<UserScriptRule> UsedByRules = default) : UserScriptCatalogResult
    {
        /// <summary>Exact rule references preventing removal; empty for other refusals.</summary>
        public ImmutableArray<UserScriptRule> UsedByRules { get; init; } = UsedByRules.IsDefault ? [] : UsedByRules;

        /// <summary>Preserves the original single-value deconstruction.</summary>
        public void Deconstruct(out UserScriptStoreFailure failure)
        {
            failure = Failure;
        }
    }
}

/// <summary>
/// Extends existing library/approval owners with catalog queries and settings writes, never another runner.
/// Import and approval failures retain their existing types. First-run prompts come from RuleRun;
/// the caller passes explicitly confirmed exact hashes through RuleRunRequest.AllowedScriptHashes,
/// or explicitly persists consent through SetApprovalAsync. A general confirmation is insufficient.
/// </summary>
public interface IUserScriptCatalog : IUserScriptLibrary, IUserScriptApprovalRepository
{
    /// <summary>
    /// Lists verified versions and declared usage with a run-local global skip set. Reading never
    /// approves, executes, or persists skips. Stale identities remain declared but cannot skip a changed hash.
    /// </summary>
    ValueTask<UserScriptCatalogResult> ReadCatalogAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the complete ordered global list atomically against the catalog revision.
    /// Refuses stale revisions, duplicates, absent versions, fractional or out-of-bound timeouts,
    /// and unknown or wrong-language interpreters without writing. Never approves or executes.
    /// </summary>
    ValueTask<UserScriptCatalogResult> SaveGlobalsAsync(UserScriptGlobalsEdit edit, CancellationToken cancellationToken);

    /// <summary>
    /// Removes one exact imported version, refusing any global or rule usage and returning
    /// the rules preventing removal. A successful mutation returns the new catalog revision.
    /// </summary>
    ValueTask<UserScriptCatalogResult> RemoveAsync(UserScriptIdentity script, CancellationToken cancellationToken);
}
