// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>One dormant settings adapter over the existing library, approvals and folder custody.</summary>
internal sealed partial class UserScriptCatalog : IUserScriptCatalog
{
    private readonly UserScriptLibrary _library;
    private readonly UserScriptApprovalStore _approvals;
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
        _approvals = new(userFolder, seams.TimeProvider);
        _resolver = resolver ?? UserScriptInterpreterResolver.Production;
        _seams = seams;
    }

    public async ValueTask<UserScriptCatalogResult> ReadCatalogAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skippedGlobals);
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            return new UserScriptCatalogResult.Ready(await ReadUnderLockAsync(skippedGlobals, cancellationToken).ConfigureAwait(false));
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
            UserScriptCatalogSnapshot before = await ReadUnderLockAsync([], cancellationToken).ConfigureAwait(false);
            if (edit.Revision != before.Revision)
            {
                return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.StaleRevision);
            }

            UserScriptStoreFailure? failure = ValidateGlobals(edit.Entries, before.Entries, before.Interpreters);
            if (failure is { } reason)
            {
                return new UserScriptCatalogResult.Refused(reason);
            }

            byte[] bytes = SerializeGlobals(edit.Entries);
            long revision = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
            await UserScriptUserFolder.WriteGlobalsAsync(Path.Combine(_folder.Root, GlobalsFileName), bytes,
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
            UserScriptCatalogSnapshot before = await ReadUnderLockAsync([], cancellationToken).ConfigureAwait(false);
            UserScriptCatalogEntry? entry = before.Entries.FirstOrDefault(item => item.Script == script);
            if (entry is null)
            {
                return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.NotFound);
            }

            if (!entry.UsedByRules.IsEmpty || before.Globals.Any(item => item.Script == script))
            {
                return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.InUse, entry.UsedByRules);
            }

            HashSet<string> hashes = await ReadApprovalsUnderLockAsync(cancellationToken).ConfigureAwait(false);
            // Revoke first, including aliases of the same content. A failed deletion
            // can leave an unapproved version, never a deleted version's orphan grant.
            await _approvals.SetApprovalUnderLockAsync(hashes, script.Sha256, false, cancellationToken).ConfigureAwait(false);
            long revision = await _library.RemoveUnderLockAsync(script, cancellationToken).ConfigureAwait(false);
            return new UserScriptCatalogResult.Ready(before with
            {
                Entries = [.. before.Entries.Where(item => item.Script != script)
                    .Select(item => item.Script.Sha256 == script.Sha256 ? item with { Approved = false } : item)],
                Revision = revision,
            });
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return Refused(exception);
        }
    }

    public async ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
    {
        try
        {
            return await _library.ImportAsync(name, sourcePath, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return UserScriptLibraryResult.Refused(UserScriptStoreFailure.Unavailable);
        }
    }

    public async ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identity);
        try
        {
            return await _library.ReadAsync(identity, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return UserScriptLibraryResult.Refused(UserScriptStoreFailure.Unavailable);
        }
    }

    public async ValueTask<UserScriptApprovalResult> ReadApprovalAsync(string sha256, CancellationToken cancellationToken)
    {
        if (!UserScriptIdentity.IsValidSha256(sha256))
        {
            return new(false, UserScriptStoreFailure.InvalidApprovalDocument);
        }

        try
        {
            return await _approvals.ReadApprovalAsync(sha256, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new(false, UserScriptStoreFailure.Unavailable);
        }
    }

    public async ValueTask<UserScriptApprovalResult> SetApprovalAsync(string sha256, bool approved, CancellationToken cancellationToken)
    {
        if (!UserScriptIdentity.IsValidSha256(sha256))
        {
            return new(false, UserScriptStoreFailure.InvalidApprovalDocument);
        }

        try
        {
            return await _approvals.SetApprovalAsync(sha256, approved, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new(false, UserScriptStoreFailure.Unavailable);
        }
    }

    public async ValueTask<bool> IsApprovedAsync(string sha256, CancellationToken cancellationToken)
    {
        return (await ReadApprovalAsync(sha256, cancellationToken).ConfigureAwait(false)).Approved;
    }

    public async ValueTask ApproveAsync(string sha256, CancellationToken cancellationToken)
    {
        UserScriptApprovalResult result = await SetApprovalAsync(sha256, true, cancellationToken).ConfigureAwait(false);
        if (result.Failure is { } failure)
        {
            throw new UserScriptApprovalPersistenceException(failure);
        }
    }

    private async ValueTask<UserScriptCatalogSnapshot> ReadUnderLockAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        CancellationToken cancellationToken)
    {
        HashSet<string> approved = await ReadApprovalsUnderLockAsync(cancellationToken).ConfigureAwait(false);
        ImmutableArray<UserScriptIdentity> versions = await _library.ListUnderLockAsync(cancellationToken).ConfigureAwait(false);
        ImmutableArray<UserScriptInterpreter> interpreters = await _resolver.ReadKnownAsync(_seams.ReadInterpreterVersion,
            cancellationToken).ConfigureAwait(false);
        ImmutableArray<UserScriptCatalogEntry>.Builder entries = ImmutableArray.CreateBuilder<UserScriptCatalogEntry>();
        foreach (UserScriptIdentity script in versions)
        {
            ImmutableArray<UserScriptRule> rules = await _seams.ReadRulesUsingScript(script, cancellationToken).ConfigureAwait(false);
            if (rules.IsDefault || rules.Any(static rule => rule is null))
            {
                throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
            }

            entries.Add(new(script, script.Name.EndsWith(".py", StringComparison.OrdinalIgnoreCase)
                ? UserScriptLanguage.Python : UserScriptLanguage.PowerShell, approved.Contains(script.Sha256), rules));
        }

        ImmutableArray<UserScriptCatalogEntry> catalog = entries.ToImmutable();
        ImmutableArray<UserScriptGlobalEntry> globals = await ReadGlobalsAsync(cancellationToken).ConfigureAwait(false);
        if (ValidateGlobals(globals, catalog, interpreters) is { } failure)
        {
            throw new UserScriptUserFolder.StoreException(failure);
        }

        long revision = await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false);
        return new(catalog, globals, skippedGlobals, null, revision, interpreters);
    }

    private async ValueTask<HashSet<string>> ReadApprovalsUnderLockAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _approvals.ReadHashesUnderLockAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (System.Text.Json.JsonException)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.InvalidApprovalDocument);
        }
    }

    private static bool IsStoreFailure(Exception exception)
    {
        return exception is IOException or UnauthorizedAccessException or NotSupportedException or OperationCanceledException;
    }

    private static UserScriptCatalogResult.Refused Refused(Exception exception)
    {
        return new(UserScriptUserFolder.Failure(exception));
    }
}

/// <summary>Injected reads reuse rule/process owners; no rule scanning or process lifecycle belongs to the catalog.</summary>
internal sealed record UserScriptCatalogSeams(TimeProvider TimeProvider,
    Func<UserScriptIdentity, CancellationToken, ValueTask<ImmutableArray<UserScriptRule>>> ReadRulesUsingScript,
    Func<ResolvedUserScriptInterpreter, CancellationToken, ValueTask<string?>> ReadInterpreterVersion)
{
    internal Func<CancellationToken, ValueTask> BeforeGlobalsReplace { get; init; } = ContinueAsync;

    private static ValueTask ContinueAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }
}
