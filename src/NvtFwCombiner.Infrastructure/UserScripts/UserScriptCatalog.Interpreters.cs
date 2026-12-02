// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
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
            UserScriptInterpreterSettings settings = await ReadInterpreterSettingsUnderLockAsync(cancellationToken).ConfigureAwait(false);
            return new UserScriptInterpreterSettingsResult.Ready(settings, revision);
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
        if (!ValidInterpreterPaths(edit.Settings))
        {
            return new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.InvalidInterpreterPath);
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
            _ = await ReadInterpreterSettingsUnderLockAsync(cancellationToken).ConfigureAwait(false);
            if (edit.Revision != current)
            {
                return new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.StaleRevision);
            }

            long revision = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
            await UserScriptUserFolder.WriteGlobalsAsync(Path.Combine(_folder.Root, InterpretersFileName), bytes,
                _seams.BeforeInterpreterSettingsReplace, cancellationToken).ConfigureAwait(false);
            return new UserScriptInterpreterSettingsResult.Ready(edit.Settings, revision);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return new UserScriptInterpreterSettingsResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }

    private async ValueTask<UserScriptInterpreterSettings> ReadInterpreterSettingsUnderLockAsync(CancellationToken cancellationToken)
    {
        try
        {
            byte[] bytes = await UserScriptUserFolder.ReadAsync(Path.Combine(_folder.Root, InterpretersFileName),
                MaximumInterpreterSettingsBytes, cancellationToken).ConfigureAwait(false);
            UserScriptInterpretersDocument document = JsonSerializer.Deserialize(bytes,
                UserScriptSettingsJson.Default.UserScriptInterpretersDocument) ?? throw new JsonException();
            if (document.SchemaVersion != 1)
            {
                throw new JsonException();
            }

            UserScriptInterpreterSettings settings = new(document.PythonPath, document.PowerShellPath);
            return ValidInterpreterPaths(settings) ? settings
                : throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.InvalidInterpreterPath);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new UserScriptInterpreterSettings();
        }
        catch (JsonException)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
        }
    }

    private static bool ValidInterpreterPaths(UserScriptInterpreterSettings settings)
    {
        return UserScriptInterpreterResolver.IsConfiguredPathValid(settings.PythonPath) &&
            UserScriptInterpreterResolver.IsConfiguredPathValid(settings.PowerShellPath);
    }
}

internal sealed record UserScriptInterpretersDocument
{
    public required int SchemaVersion { get; init; }
    public required string? PythonPath { get; init; }
    public required string? PowerShellPath { get; init; }
}

[JsonSerializable(typeof(UserScriptInterpretersDocument))]
internal sealed partial class UserScriptSettingsJson;
