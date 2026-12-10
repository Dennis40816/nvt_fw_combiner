// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.RuleRun;

namespace NvtFwCombiner.Infrastructure.UserScripts;

// Invocation-local settings only; the catalog remains the sole persisted owner.
internal sealed record UserScriptExecutionSettings(ImmutableArray<UserScriptSequenceStep> Globals,
    UserScriptInterpreterSettings Interpreters, long Revision);

internal sealed partial class UserScriptCatalog
{
    // Dormant preparation: no version probes, process creation or production registration.
    internal async ValueTask<(UserScriptExecutionSettings? Settings, UserScriptStoreFailure? Failure)> ReadExecutionSettingsAsync(
        ImmutableHashSet<UserScriptIdentity> skippedGlobals, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skippedGlobals);
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            UserScriptInterpreterSettings settings = await ReadInterpreterSettingsUnderLockAsync(cancellationToken).ConfigureAwait(false);
            ImmutableArray<UserScriptInterpreter> interpreters = await _resolver.ReadKnownAsync(settings, null,
                cancellationToken).ConfigureAwait(false);
            UserScriptCatalogSnapshot catalog = await ReadUnderLockAsync(skippedGlobals, interpreters, skippedGlobals,
                cancellationToken).ConfigureAwait(false);
            return (new(SavedRuleScriptProjection.ProjectGlobals(catalog), settings, catalog.Revision), null);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return (null, UserScriptUserFolder.Failure(exception));
        }
    }
}
