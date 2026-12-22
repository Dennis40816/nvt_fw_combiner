// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptCatalog
{
    public async ValueTask<UserScriptRunPreparationResult> PrepareRunAsync(UserScriptRunPreparationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        UserScriptCatalogResult catalog = await ReadCatalogAsync([], forRun: true, cancellationToken).ConfigureAwait(false);
        return catalog switch
        {
            UserScriptCatalogResult.Ready ready => UserScriptRunPreparation.FromCatalog(ready.Snapshot, request),
            UserScriptCatalogResult.Refused refused => new UserScriptRunPreparationResult.Refused(refused.Failure),
            _ => throw new InvalidOperationException("Unknown catalog result."),
        };
    }
}
