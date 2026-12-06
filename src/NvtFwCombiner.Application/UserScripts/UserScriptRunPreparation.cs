// Copyright (c) 2026. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Owned consent for one Customized Merge attempt, optionally bound to an earlier preparation.</summary>
public sealed class UserScriptRunPreparationRequest(long? expectedRevision = null,
    IEnumerable<string>? allowedScriptHashes = null, IEnumerable<string>? inputSlots = null)
{
    /// <summary>Null for initial preparation; otherwise the exact settings revision being confirmed.</summary>
    public long? ExpectedRevision { get; } = expectedRevision;

    /// <summary>Validated exact hashes for this attempt only; never persisted.</summary>
    public FrozenSet<string> AllowedScriptHashes { get; } = UserScriptIdentity.OwnAllowedHashes(allowedScriptHashes);

    /// <summary>Retained binding identities to admit before asking for consent; never normalized.</summary>
    public IReadOnlyList<string> InputSlots { get; } = Array.AsReadOnly(inputSlots?.ToArray() ?? []);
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
        if (!snapshot.Globals.IsEmpty && UserScriptInput.FindUnsupportedSlot(request.InputSlots) is { } binding)
        {
            return new UserScriptRunPreparationResult.UnsupportedInput(binding);
        }

        using JsonDocument parameters = JsonDocument.Parse("{}");
        ImmutableArray<UserScriptSequenceStep>.Builder steps = ImmutableArray.CreateBuilder<UserScriptSequenceStep>();
        foreach (UserScriptGlobalEntry global in snapshot.Globals)
        {
            UserScriptCatalogEntry entry = snapshot.Entries.First(item => item.Script == global.Script);
            if (!snapshot.Interpreters.Any(item => item.Language == entry.Language))
            {
                return new UserScriptRunPreparationResult.Refused(UserScriptStoreFailure.InterpreterNotFound);
            }

            steps.Add(new(global.Script, entry.Language, parameters.RootElement,
                global.Timeout is { } timeout ? checked((int)timeout.TotalSeconds) : UserScriptLimits.DefaultTimeoutSeconds));
        }

        UserScriptRunPreparation preparation = new(snapshot.Revision, steps.ToImmutable(), snapshot.Interpreters);
        ImmutableArray<RuleRunConfirmation> missing = RuleRunConfirmation.ForScripts(snapshot.Globals
            .Where(global => !request.AllowedScriptHashes.Contains(global.Script.Sha256))
            .Select(static global => global.Script));
        return missing.IsEmpty
            ? !snapshot.Globals.IsEmpty && request.ExpectedRevision is null
                ? new UserScriptRunPreparationResult.Refused(UserScriptStoreFailure.StaleRevision)
                : new UserScriptRunPreparationResult.Ready(preparation)
            : new UserScriptRunPreparationResult.ConfirmationRequired(preparation, new(missing));
    }
}

/// <summary>Preparation outcomes without output bytes, executable paths or partial execution.</summary>
public abstract record UserScriptRunPreparationResult
{
    private UserScriptRunPreparationResult() { }

    /// <summary>Every global hash is allowed for this attempt, including an empty global list.</summary>
    public sealed record Ready(UserScriptRunPreparation Preparation) : UserScriptRunPreparationResult;

    /// <summary>One complete RuleRun confirmation list; retry with these hashes and this revision.</summary>
    public sealed record ConfirmationRequired(UserScriptRunPreparation Preparation,
        RuleRunResult.ConfirmationRequired Confirmation) : UserScriptRunPreparationResult;

    /// <summary>A typed catalog or stale-settings refusal without a usable preparation.</summary>
    public sealed record Refused(UserScriptStoreFailure Failure) : UserScriptRunPreparationResult;

    /// <summary>A retained input identity cannot be staged safely; no consent may be requested.</summary>
    public sealed record UnsupportedInput(string BindingId) : UserScriptRunPreparationResult;
}

/// <summary>Prepares globals for Customized Merge through the accepted composition route.</summary>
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
