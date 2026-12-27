// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Host evidence retained without reclassifying mutations or changing the output name.</summary>
public sealed record UserScriptRunAudit(ImmutableArray<UserScriptSequenceAudit> Steps)
{
    /// <summary>True only when an applicable user script actually returned usable bytes.</summary>
    public bool ProcessedByUserScript => Steps.Any(static step => step.Disposition == UserScriptSequenceDisposition.Ran);
}

/// <summary>One verified imported version with declared rule references.</summary>
public sealed record UserScriptCatalogEntry(UserScriptIdentity Script, UserScriptLanguage Language,
    ImmutableArray<UserScriptRule> UsedByRules)
{
    /// <summary>Catalogs cannot grant consent; each run must confirm its exact hashes.</summary>
    public bool Approved { get; }
}

/// <summary>
/// Immutable library and per-run global selection. SkippedGlobals uses exact identities, not names.
/// LastRun can retain typed run audit; the dormant production settings adapter leaves it null.
/// An empty UsedByRules list does not establish that a version is unused when RuleUsageComplete is false.
/// </summary>
public sealed record UserScriptCatalogSnapshot(ImmutableArray<UserScriptCatalogEntry> Entries,
    ImmutableArray<UserScriptGlobalEntry> Globals, ImmutableHashSet<UserScriptIdentity> SkippedGlobals,
    UserScriptRunAudit? LastRun, long Revision = 0, ImmutableArray<UserScriptInterpreter> Interpreters = default,
    bool RuleUsageComplete = false)
{
    /// <summary>Known application interpreters only; no executable paths are exposed.</summary>
    public ImmutableArray<UserScriptInterpreter> Interpreters { get; init; } = Interpreters.IsDefault ? [] : Interpreters;
}

/// <summary>Catalog query outcomes without persistent execution consent.</summary>
public abstract record UserScriptCatalogResult
{
    private UserScriptCatalogResult() { }
    /// <summary>Complete immutable catalog, including an intentionally empty catalog.</summary>
    public sealed record Ready(UserScriptCatalogSnapshot Snapshot) : UserScriptCatalogResult;
    /// <summary>A typed storage refusal with no partial rows.</summary>
    public sealed record Refused(UserScriptStoreFailure Failure,
        ImmutableArray<UserScriptRule> UsedByRules = default) : UserScriptCatalogResult
    {
        /// <summary>Exact rule references preventing removal; empty for other refusals.</summary>
        public ImmutableArray<UserScriptRule> UsedByRules { get; init; } = UsedByRules.IsDefault ? [] : UsedByRules;

        /// <summary>Existing producer context: a script name, settings file or storage folder.</summary>
        public string? Subject { get; init; }
        /// <summary>Language of a rejected interpreter path, when available.</summary>
        public UserScriptLanguage? Language { get; init; }

        /// <summary>Preserves the original single-value deconstruction.</summary>
        public void Deconstruct(out UserScriptStoreFailure failure)
        {
            failure = Failure;
        }
    }
}

/// <summary>
/// Extends the existing library owner with catalog queries and settings writes, never another runner.
/// Import failures retain their existing types. The caller supplies confirmed hashes through
/// UserScriptRunPreparationRequest.AllowedScriptHashes for that run only. A general confirmation and saved approvals are insufficient.
/// </summary>
public interface IUserScriptCatalog : IUserScriptLibrary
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
