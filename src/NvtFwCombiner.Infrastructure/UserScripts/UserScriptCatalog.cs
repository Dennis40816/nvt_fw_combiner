// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>One dormant settings adapter over the existing library and folder custody.</summary>
internal sealed partial class UserScriptCatalog : IUserScriptCatalog, IUserScriptInterpreterSettingsRepository, IUserScriptRunPreparation
{
    private readonly UserScriptLibrary _library;
    private readonly UserScriptUserFolder _folder;
    private readonly UserScriptInterpreterResolver _resolver;
    private readonly UserScriptCatalogSeams _seams;

    internal UserScriptCatalog(string userFolder, UserScriptCatalogSeams seams,
        UserScriptInterpreterResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(seams);
        ArgumentNullException.ThrowIfNull(seams.TimeProvider);
        ArgumentNullException.ThrowIfNull(seams.ReadRulesUsingScript);
        ArgumentNullException.ThrowIfNull(seams.ReadInterpreterVersion);
        _folder = new(userFolder, seams.TimeProvider);
        _library = new(userFolder, seams.TimeProvider);
        _resolver = resolver ?? UserScriptInterpreterResolver.Production;
        _seams = seams;
    }

    public ValueTask<UserScriptCatalogResult> ReadCatalogAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        CancellationToken cancellationToken)
    {
        return ReadCatalogAsync(skippedGlobals, forRun: false, cancellationToken);
    }

    private async ValueTask<UserScriptCatalogResult> ReadCatalogAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        bool forRun, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skippedGlobals);
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            // A run without globals starts no interpreter, so stale interpreter settings must not refuse it.
            return forRun && (await ReadGlobalsAsync(cancellationToken).ConfigureAwait(false)).IsEmpty
                ? new UserScriptCatalogResult.Ready(new([], [], skippedGlobals, null, await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false), [], RuleUsageComplete: false))
                : await ReadUnderLockAsync(skippedGlobals, forRun, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return Refused(exception);
        }
    }

    public async ValueTask<UserScriptCatalogResult> SaveGlobalsAsync(UserScriptGlobalsEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            UserScriptCatalogResult read = await ReadUnderLockAsync([], forRun: false, cancellationToken).ConfigureAwait(false);
            if (read is UserScriptCatalogResult.Refused) { return read; }
            UserScriptCatalogSnapshot before = ((UserScriptCatalogResult.Ready)read).Snapshot;
            if (edit.Revision != before.Revision)
            {
                return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.StaleRevision);
            }

            UserScriptCatalogResult.Refused? failure = ValidateGlobals(edit.Entries, before.Entries, before.Interpreters);
            if (failure is not null)
            {
                return failure;
            }

            byte[] bytes = SerializeGlobals(edit.Entries);
            long revision = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
            await _folder.WriteGlobalsAsync(Path.Combine(_folder.Root, GlobalsFileName), bytes,
                _seams.BeforeGlobalsReplace, cancellationToken).ConfigureAwait(false);
            return new UserScriptCatalogResult.Ready(before with { Globals = edit.Entries, Revision = revision });
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return Refused(exception);
        }
    }

    public async ValueTask<UserScriptCatalogResult> RemoveAsync(UserScriptIdentity script, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            UserScriptCatalogResult read = await ReadUnderLockAsync([], forRun: false, cancellationToken).ConfigureAwait(false);
            if (read is UserScriptCatalogResult.Refused) { return read; }
            UserScriptCatalogSnapshot before = ((UserScriptCatalogResult.Ready)read).Snapshot;
            UserScriptCatalogEntry? entry = before.Entries.FirstOrDefault(item => item.Script == script);
            if (entry is null)
            {
                return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.NotFound);
            }

            if (!entry.UsedByRules.IsEmpty || before.Globals.Any(item => item.Script == script))
            {
                return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.InUse, entry.UsedByRules);
            }

            long revision = await _library.RemoveUnderLockAsync(script, cancellationToken).ConfigureAwait(false);
            return new UserScriptCatalogResult.Ready(before with
            {
                Entries = [.. before.Entries.Where(item => item.Script != script)],
                Revision = revision,
            });
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return Refused(exception);
        }
    }

    public ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
    {
        return _library.ImportAsync(name, sourcePath, cancellationToken);
    }

    public ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
    {
        return _library.ReadAsync(identity, cancellationToken);
    }

    private async ValueTask<UserScriptCatalogResult> ReadUnderLockAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        bool forRun, CancellationToken cancellationToken)
    {
        ImmutableArray<UserScriptIdentity> versions = await _library.ListUnderLockAsync(cancellationToken).ConfigureAwait(false);
        // Only the settings are used here. The revision is read after validation, so a damaged file keeps its own failure.
        UserScriptInterpreterSettingsResult read = await ReadInterpreterSettingsUnderLockAsync(0, cancellationToken).ConfigureAwait(false);
        if (read is UserScriptInterpreterSettingsResult.Refused refused)
        {
            return new UserScriptCatalogResult.Refused(refused.Failure) { Subject = refused.Path, Language = refused.Language };
        }
        UserScriptInterpreterSettings settings = ((UserScriptInterpreterSettingsResult.Ready)read).Settings;
        ImmutableArray<UserScriptInterpreter> interpreters = await _resolver.ReadKnownAsync(settings, _seams.ReadInterpreterVersion,
            allowMissingConfigured: forRun, cancellationToken).ConfigureAwait(false);
        ImmutableArray<UserScriptCatalogEntry>.Builder entries = ImmutableArray.CreateBuilder<UserScriptCatalogEntry>();
        foreach (UserScriptIdentity script in versions)
        {
            ImmutableArray<UserScriptRule> rules = await _seams.ReadRulesUsingScript(script, cancellationToken).ConfigureAwait(false);
            if (rules.IsDefault || rules.Any(static rule => rule is null))
            {
                throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
            }

            entries.Add(new(script, script.Name.EndsWith(".py", StringComparison.OrdinalIgnoreCase)
                ? UserScriptLanguage.Python : UserScriptLanguage.PowerShell, rules));
        }

        ImmutableArray<UserScriptCatalogEntry> catalog = entries.ToImmutable();
        ImmutableArray<UserScriptGlobalEntry> globals = await ReadGlobalsAsync(cancellationToken).ConfigureAwait(false);
        // Run preparation checks interpreter availability after applying the run's skips.
        ImmutableArray<UserScriptGlobalEntry> globalsToValidate = forRun
            ? [.. globals.Select(entry => entry.Interpreter is { } id && !interpreters.Any(item => item.Id == id)
                ? entry with { Interpreter = null } : entry)]
            : globals;
        if (ValidateGlobals(globalsToValidate, catalog, interpreters) is { } failure)
        {
            return failure;
        }

        long revision = await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false);
        return new UserScriptCatalogResult.Ready(new(catalog, globals, skippedGlobals, null, revision, interpreters, RuleUsageComplete: false));
    }

    private static bool IsStoreFailure(Exception exception)
    {
        return exception is IOException or UnauthorizedAccessException or NotSupportedException or OperationCanceledException;
    }

    private UserScriptCatalogResult.Refused Refused(Exception exception)
    {
        UserScriptStoreFailure failure = UserScriptUserFolder.Failure(exception);
        return new(failure)
        {
            Subject = failure == UserScriptStoreFailure.InvalidGlobals
            ? GlobalsFileName : failure == UserScriptStoreFailure.Unavailable ? _folder.Root : null
        };
    }
}

/// <summary>Injected reads reuse rule/process owners; no rule scanning or process lifecycle belongs to the catalog.</summary>
internal sealed record UserScriptCatalogSeams(TimeProvider TimeProvider,
    Func<UserScriptIdentity, CancellationToken, ValueTask<ImmutableArray<UserScriptRule>>> ReadRulesUsingScript,
    Func<ResolvedUserScriptInterpreter, CancellationToken, ValueTask<string?>> ReadInterpreterVersion)
{
    internal Func<CancellationToken, ValueTask> BeforeGlobalsReplace { get; init; } = ContinueAsync;
    internal Func<CancellationToken, ValueTask> BeforeInterpreterSettingsReplace { get; init; } = ContinueAsync;

    private static ValueTask ContinueAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }
}
