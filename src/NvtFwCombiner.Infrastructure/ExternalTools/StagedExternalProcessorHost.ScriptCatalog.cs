// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

public sealed partial class StagedExternalProcessorHost
{
    internal const int CatalogInterpreterProbeTimeoutSeconds = 5;

    // Callers supply known rule references. Catalog snapshots explicitly mark
    // that usage inventory as incomplete; this factory never activates execution.
    internal UserScriptCatalog CreateUserScriptCatalog(string userFolder, TimeProvider timeProvider,
        Func<UserScriptIdentity, CancellationToken, ValueTask<ImmutableArray<UserScriptRule>>> readRulesUsingScript,
        UserScriptInterpreterResolver? resolver = null)
    {
        return new UserScriptCatalog(userFolder,
            new UserScriptCatalogSeams(timeProvider, readRulesUsingScript, ReadCatalogInterpreterVersionAsync), resolver);
    }

    internal StagedExternalProcessorHost CreateUserScriptExecutionHost(UserScriptExecutionSettings settings,
        IUserScriptApprovalStore approvals, TimeProvider timeProvider, UserScriptInterpreterResolver? resolver = null)
    {
        return new(_stagingRoot, _processRunner, new UserScriptProcessorAdapter(approvals, settings.Interpreters,
            resolver ?? UserScriptInterpreterResolver.Production, timeProvider));
    }

    private async ValueTask<string?> ReadCatalogInterpreterVersionAsync(ResolvedUserScriptInterpreter interpreter,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string directory = Path.Combine(_stagingRoot, "catalog-version-" + Guid.NewGuid().ToString("N"));
        using ExternalStagingDirectory staging = ExternalStagingDirectory.TryAcquire(directory)
            ?? throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);

        ExternalProcessStartInfo command = new(interpreter.ExecutablePath, directory, interpreter.VersionArguments(),
            TimeSpan.FromSeconds(CatalogInterpreterProbeTimeoutSeconds), UserScriptEnvironment.Create(interpreter.Language, directory));
        ExternalProcessResult result;
        try
        {
            result = await _processRunner.RunAsync(command, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is ExternalProcessStartFailedException or ExternalProcessCleanupCapacityException)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
        }

        if (UserProcessFailure(result) is not null)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
        }

        string version = string.IsNullOrWhiteSpace(result.StandardOutput)
            ? result.StandardError.Trim() : result.StandardOutput.Trim();
        return version.Length is > 0 and <= 256 ? version : null;
    }
}
