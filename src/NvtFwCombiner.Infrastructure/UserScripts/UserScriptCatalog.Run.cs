// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptCatalog
{
    public async ValueTask<UserScriptRunPreparationResult> PrepareRunAsync(UserScriptRunPreparationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            // A fresh empty-list run needs no writable custody or unrelated revision ledger.
            if ((await ReadGlobalsAsync(cancellationToken).ConfigureAwait(false)).IsEmpty)
            {
                long revision = request.ExpectedRevision is null ? 0
                    : await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false);
                return UserScriptRunPreparation.FromCatalog(new([], [], [], null, revision, []), request);
            }
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            UserScriptCatalogSnapshot snapshot = await ReadUnderLockAsync([], cancellationToken).ConfigureAwait(false);
            return UserScriptRunPreparation.FromCatalog(snapshot, request);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return new UserScriptRunPreparationResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }
}
