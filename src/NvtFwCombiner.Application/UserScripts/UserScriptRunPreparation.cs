// Copyright (c) 2026. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>A stable confirmation identity with its affected subject.</summary>
public sealed record UserScriptConfirmation(string Code, string Subject)
{
    /// <summary>Exact script digest when script consent is needed, otherwise absent.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sha256 { get; init; }

    internal static ImmutableArray<UserScriptConfirmation> ForScripts(IEnumerable<UserScriptIdentity> scripts)
    {
        return [.. scripts.Distinct().Select(static script => new UserScriptConfirmation("rule.script.approval-required", script.Name)
        { Sha256 = script.Sha256 })];
    }
}

/// <summary>All missing script approvals for a single attempt.</summary>
public sealed record UserScriptConfirmations(ImmutableArray<UserScriptConfirmation> Confirmations);

/// <summary>Owned consent and global skips for one Customized Merge attempt, optionally bound to an earlier preparation.</summary>
public sealed class UserScriptRunPreparationRequest(long? expectedRevision = null,
    IEnumerable<string>? allowedScriptHashes = null, IEnumerable<UserScriptIdentity>? skippedScripts = null)
{
    /// <summary>Null for initial preparation; otherwise the exact settings revision being confirmed.</summary>
    public long? ExpectedRevision { get; } = expectedRevision;

    /// <summary>Validated exact hashes for this attempt only; never persisted.</summary>
    public FrozenSet<string> AllowedScriptHashes { get; } = UserScriptIdentity.OwnAllowedHashes(allowedScriptHashes);

    /// <summary>
    /// Exact name and hash identities the caller skips for this attempt only; never persisted by this port.
    /// A skipped global is neither read nor run and needs no consent. A changed hash is a new identity,
    /// so a stale entry skips nothing and the changed global still needs consent.
    /// </summary>
    public FrozenSet<UserScriptIdentity> SkippedScripts { get; } = (skippedScripts ?? []).ToFrozenSet();
}

/// <summary>Path-free global sequence and interpreter observations from one catalog revision.</summary>
public sealed record UserScriptRunPreparation(long Revision, ImmutableArray<UserScriptSequenceStep> Globals,
    ImmutableArray<UserScriptInterpreter> Interpreters)
{
    /// <summary>Projects a catalog already admitted by its owner, without running scripts or persisting consent.</summary>
    public static UserScriptRunPreparationResult FromCatalog(UserScriptCatalogSnapshot snapshot,
        UserScriptRunPreparationRequest request)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(request);
        if (request.ExpectedRevision is { } revision && revision != snapshot.Revision)
        {
            return new UserScriptRunPreparationResult.Refused(UserScriptStoreFailure.StaleRevision);
        }

        using JsonDocument parameters = JsonDocument.Parse("{}");
        ImmutableArray<UserScriptSequenceStep>.Builder steps = ImmutableArray.CreateBuilder<UserScriptSequenceStep>();
        foreach (UserScriptGlobalEntry global in snapshot.Globals)
        {
            UserScriptCatalogEntry entry = snapshot.Entries.First(item => item.Script == global.Script);
            if (!request.SkippedScripts.Contains(global.Script) && !snapshot.Interpreters.Any(item => item.Language == entry.Language))
            {
                return new UserScriptRunPreparationResult.Refused(UserScriptStoreFailure.InterpreterNotFound);
            }

            steps.Add(new(global.Script, entry.Language, parameters.RootElement,
                global.Timeout is { } timeout ? checked((int)timeout.TotalSeconds) : UserScriptLimits.DefaultTimeoutSeconds));
        }

        UserScriptRunPreparation preparation = new(snapshot.Revision, steps.ToImmutable(), snapshot.Interpreters);
        ImmutableArray<UserScriptConfirmation> missing = UserScriptConfirmation.ForScripts(snapshot.Globals
            .Where(global => !request.SkippedScripts.Contains(global.Script) &&
                !request.AllowedScriptHashes.Contains(global.Script.Sha256))
            .Select(static global => global.Script));
        return missing.IsEmpty ? new UserScriptRunPreparationResult.Ready(preparation)
            : new UserScriptRunPreparationResult.ConfirmationRequired(preparation, new(missing));
    }
}

/// <summary>Preparation outcomes without output bytes, executable paths or partial execution.</summary>
public abstract record UserScriptRunPreparationResult
{
    private UserScriptRunPreparationResult() { }

    /// <summary>Every global hash is allowed for this attempt, including an empty global list.</summary>
    public sealed record Ready(UserScriptRunPreparation Preparation) : UserScriptRunPreparationResult;

    /// <summary>One complete confirmation list. Retry with these hashes and this revision.</summary>
    public sealed record ConfirmationRequired(UserScriptRunPreparation Preparation,
        UserScriptConfirmations Confirmation) : UserScriptRunPreparationResult;

    /// <summary>A typed catalog or stale-settings refusal without a usable preparation.</summary>
    public sealed record Refused(UserScriptStoreFailure Failure) : UserScriptRunPreparationResult;
}

/// <summary>Prepares globals for Customized Merge only; no production run or Bootstrap registration yet.</summary>
public interface IUserScriptRunPreparation
{
    /// <summary>
    /// Reads the current catalog and checks the expected revision. Never executes a user script.
    /// Catalog discovery may start version-only probes for configured interpreters, even before consent.
    /// The eventual run must recheck this revision before mapping or script execution.
    /// </summary>
    ValueTask<UserScriptRunPreparationResult> PrepareRunAsync(UserScriptRunPreparationRequest request,
        CancellationToken cancellationToken);
}
