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
    IEnumerable<string>? allowedScriptHashes = null, IEnumerable<UserScriptIdentity>? skippedScripts = null,
    ImmutableArray<UserScriptIdentity>? ruleSkips = null)
{
    internal ImmutableArray<UserScriptIdentity> RuleSkips { get; } = ruleSkips ?? [];

    /// <summary>Null for initial preparation; otherwise the exact settings revision being confirmed.</summary>
    public long? ExpectedRevision { get; } = expectedRevision;

    /// <summary>Validated exact hashes for this attempt only; never persisted.</summary>
    public FrozenSet<string> AllowedScriptHashes { get; } = UserScriptIdentity.OwnAllowedHashes(allowedScriptHashes);

    /// <summary>
    /// Exact name and hash identities the caller skips for this attempt only; never persisted by this port.
    /// A skipped global is neither read nor run and needs no consent. A changed saved skip needs a new choice.
    /// </summary>
    public FrozenSet<UserScriptIdentity> SkippedScripts { get; } = (skippedScripts ?? []).Concat(ruleSkips ?? []).ToFrozenSet();
}

/// <summary>Initial Build selection. A changed saved skip has no decision until the user chooses.</summary>
public sealed record UserScriptBuildChoice(UserScriptIdentity Script, bool? Run, bool HasInterpreter)
{
    /// <summary>Only a selected script needs its interpreter, including after a change in Build settings.</summary>
    public UserScriptStoreFailure? Failure => Run == true && !HasInterpreter ? UserScriptStoreFailure.InterpreterNotFound : null;
}

/// <summary>Path-free global sequence and interpreter observations from one catalog revision.</summary>
public sealed record UserScriptRunPreparation(long Revision, ImmutableArray<UserScriptSequenceStep> Globals,
    ImmutableArray<UserScriptInterpreter> Interpreters)
{
    /// <summary>All configured globals in execution order, including those that need no consent.</summary>
    public ImmutableArray<UserScriptBuildChoice> Choices { get; internal init; } = [];

    /// <summary>First replacement in saved rule order for callers that report one error at a time.</summary>
    public UserScriptIdentity? FirstChangedScript { get; internal init; }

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
        ImmutableArray<UserScriptBuildChoice>.Builder choices = ImmutableArray.CreateBuilder<UserScriptBuildChoice>();
        UserScriptIdentity[] changed = [.. request.RuleSkips
            .Where(skip => snapshot.Globals.All(global => global.Script != skip))
            .SelectMany(skip => snapshot.Globals.Where(global => global.Script.Name == skip.Name && !request.RuleSkips.Contains(global.Script)))
            .Select(static global => global.Script)];
        foreach (UserScriptGlobalEntry global in snapshot.Globals)
        {
            UserScriptCatalogEntry entry = snapshot.Entries.First(item => item.Script == global.Script);
            bool? run = changed.Contains(global.Script) ? null : !request.SkippedScripts.Contains(global.Script);
            UserScriptBuildChoice choice = new(global.Script, run, snapshot.Interpreters.Any(item => item.Language == entry.Language));
            if (choice.Failure is { } failure)
            {
                return new UserScriptRunPreparationResult.Refused(failure);
            }

            choices.Add(choice);
            steps.Add(new(global.Script, entry.Language, parameters.RootElement,
                global.Timeout is { } timeout ? checked((int)timeout.TotalSeconds) : UserScriptLimits.DefaultTimeoutSeconds));
        }

        UserScriptRunPreparation preparation = new(snapshot.Revision, steps.ToImmutable(), snapshot.Interpreters)
        {
            Choices = choices.ToImmutable(),
            FirstChangedScript = changed.FirstOrDefault(),
        };
        ImmutableArray<UserScriptConfirmation> missing = UserScriptConfirmation.ForScripts(preparation.Choices
            .Where(choice => choice.Run is null || (choice.Run == true && !request.AllowedScriptHashes.Contains(choice.Script.Sha256)))
            .Select(static choice => choice.Script));
        return missing.IsEmpty ? new UserScriptRunPreparationResult.Ready(preparation)
            : new UserScriptRunPreparationResult.ConfirmationRequired(preparation, new(missing));
    }
}

/// <summary>Preparation outcomes without output bytes, executable paths or partial execution.</summary>
public abstract record UserScriptRunPreparationResult
{
    private UserScriptRunPreparationResult() { }

    /// <summary>The same full catalog preparation for initial selection with or without missing consent.</summary>
    public UserScriptRunPreparation? Prepared => this switch
    {
        Ready ready => ready.Preparation,
        ConfirmationRequired required => required.Preparation,
        _ => null,
    };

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
