// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>One verified imported version with exact-hash approval and declared rule references.</summary>
public sealed record UserScriptCatalogEntry(UserScriptIdentity Script, UserScriptLanguage Language,
    bool Approved, ImmutableArray<UserScriptRule> UsedByRules);

/// <summary>
/// Immutable library and per-run global selection. SkippedGlobals uses exact identities, not names.
/// LastRun is absent before a run and retains existing typed warnings and skip/applicability audit.
/// </summary>
public sealed record UserScriptCatalogSnapshot(ImmutableArray<UserScriptCatalogEntry> Entries,
    ImmutableArray<UserScriptSequenceStep> Globals, ImmutableHashSet<UserScriptIdentity> SkippedGlobals,
    RuleRunScriptAudit? LastRun);

/// <summary>Catalog query outcomes; a failed approval read cannot produce an approved catalog.</summary>
public abstract record UserScriptCatalogResult
{
    private UserScriptCatalogResult() { }
    /// <summary>Complete immutable catalog, including an intentionally empty catalog.</summary>
    public sealed record Ready(UserScriptCatalogSnapshot Snapshot) : UserScriptCatalogResult;
    /// <summary>A typed storage refusal with no partial approved rows.</summary>
    public sealed record Refused(UserScriptStoreFailure Failure) : UserScriptCatalogResult;
}

/// <summary>
/// Extends existing library/approval owners with a query projection, never another importer or runner.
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
}
