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
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            // Empty globals must not depend on unrelated interpreter settings or version probes.
            UserScriptCatalogSnapshot snapshot = (await ReadGlobalsAsync(cancellationToken).ConfigureAwait(false)).IsEmpty
                ? new([], [], [], null, await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false), [])
                : await ReadUnderLockAsync([], cancellationToken).ConfigureAwait(false);
            return UserScriptRunPreparation.FromCatalog(snapshot, request);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return new UserScriptRunPreparationResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }
}
