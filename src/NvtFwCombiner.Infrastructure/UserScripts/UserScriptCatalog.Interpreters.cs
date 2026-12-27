// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptCatalog
{
    internal const string InterpretersFileName = "script-interpreters.json";
    internal const int MaximumInterpreterSettingsBytes = 1024 * 1024;

    public async ValueTask<UserScriptInterpreterSettingsResult> ReadInterpreterSettingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            long revision = await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false);
            return await ReadInterpreterSettingsUnderLockAsync(revision, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return new UserScriptInterpreterSettingsResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }

    public async ValueTask<UserScriptInterpreterSettingsResult> SaveInterpreterSettingsAsync(
        UserScriptInterpreterSettingsEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(edit.Settings);
        if (ValidateInterpreterPaths(edit.Settings) is { } invalid)
        {
            return invalid;
        }

        try
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new UserScriptInterpretersDocument
            {
                SchemaVersion = 1,
                PythonPath = edit.Settings.PythonPath,
                PowerShellPath = edit.Settings.PowerShellPath,
            }, UserScriptSettingsJson.Default.UserScriptInterpretersDocument);
            if (bytes.Length > MaximumInterpreterSettingsBytes)
            {
                return new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.TooLarge);
            }

            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            long current = await _folder.ReadRevisionAsync(cancellationToken).ConfigureAwait(false);
            UserScriptInterpreterSettingsResult read = await ReadInterpreterSettingsUnderLockAsync(current, cancellationToken).ConfigureAwait(false);
            if (read is UserScriptInterpreterSettingsResult.Refused) { return read; }
            if (edit.Revision != current)
            {
                return new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.StaleRevision);
            }

            long revision = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
            await _folder.WriteGlobalsAsync(Path.Combine(_folder.Root, InterpretersFileName), bytes,
                _seams.BeforeInterpreterSettingsReplace, cancellationToken).ConfigureAwait(false);
            return new UserScriptInterpreterSettingsResult.Ready(edit.Settings, revision);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return new UserScriptInterpreterSettingsResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }

    private async ValueTask<UserScriptInterpreterSettingsResult> ReadInterpreterSettingsUnderLockAsync(long revision, CancellationToken cancellationToken)
    {
        try
        {
            byte[] bytes = await _folder.ReadAsync(Path.Combine(_folder.Root, InterpretersFileName),
                MaximumInterpreterSettingsBytes, cancellationToken).ConfigureAwait(false);
            UserScriptInterpretersDocument document = JsonSerializer.Deserialize(bytes,
                UserScriptSettingsJson.Default.UserScriptInterpretersDocument) ?? throw new JsonException();
            if (document.SchemaVersion != 1)
            {
                throw new JsonException();
            }

            UserScriptInterpreterSettings settings = new(document.PythonPath, document.PowerShellPath);
            return (UserScriptInterpreterSettingsResult?)ValidateInterpreterPaths(settings)
                ?? new UserScriptInterpreterSettingsResult.Ready(settings, revision);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new UserScriptInterpreterSettingsResult.Ready(new(), revision);
        }
        catch (JsonException)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
        }
    }

    private static UserScriptInterpreterSettingsResult.Refused? ValidateInterpreterPaths(UserScriptInterpreterSettings settings)
    {
        return !UserScriptInterpreterResolver.IsConfiguredPathValid(settings.PythonPath)
            ? new(UserScriptStoreFailure.InvalidInterpreterPath) { Language = UserScriptLanguage.Python, Path = settings.PythonPath }
            : !UserScriptInterpreterResolver.IsConfiguredPathValid(settings.PowerShellPath)
                ? new(UserScriptStoreFailure.InvalidInterpreterPath) { Language = UserScriptLanguage.PowerShell, Path = settings.PowerShellPath }
                : null;
    }
}

internal sealed record UserScriptInterpretersDocument
{
    public required int SchemaVersion { get; init; }
    public required string? PythonPath { get; init; }
    public required string? PowerShellPath { get; init; }
}
