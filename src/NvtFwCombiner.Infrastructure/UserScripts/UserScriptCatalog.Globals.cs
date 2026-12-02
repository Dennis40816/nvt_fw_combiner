// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptCatalog
{
    internal const string GlobalsFileName = "script-globals.json";
    internal const int MaximumGlobalsBytes = 1024 * 1024;

    private async ValueTask<ImmutableArray<UserScriptGlobalEntry>> ReadGlobalsAsync(CancellationToken cancellationToken)
    {
        try
        {
            byte[] bytes = await UserScriptUserFolder.ReadAsync(Path.Combine(_folder.Root, GlobalsFileName), MaximumGlobalsBytes,
                cancellationToken).ConfigureAwait(false);
            UserScriptGlobalsDocument document = JsonSerializer.Deserialize(bytes,
                UserScriptSettingsJson.Default.UserScriptGlobalsDocument) ?? throw new JsonException();
            if (document.SchemaVersion != 1 || document.Entries is null)
            {
                throw new JsonException();
            }

            ImmutableArray<UserScriptGlobalEntry>.Builder entries = ImmutableArray.CreateBuilder<UserScriptGlobalEntry>();
            foreach (UserScriptGlobalDocument entry in document.Entries)
            {
                if (entry is null || !UserScriptIdentity.IsValidName(entry.Name) ||
                    !UserScriptIdentity.IsValidSha256(entry.Sha256) || entry.Sha256.Any(char.IsAsciiLetterUpper))
                {
                    throw new JsonException();
                }

                entries.Add(new(new UserScriptIdentity(entry.Name, entry.Sha256),
                    entry.TimeoutSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
                    entry.InterpreterId is { } id ? new UserScriptInterpreterId(id) : null));
            }

            return entries.ToImmutable();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (JsonException)
        {
            // The unchanged port has no InvalidGlobalsDocument member.
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.InvalidGlobals);
        }
    }

    private static byte[] SerializeGlobals(ImmutableArray<UserScriptGlobalEntry> entries)
    {
        UserScriptGlobalsDocument document = new()
        {
            SchemaVersion = 1,
            Entries = [.. entries.Select(static entry => new UserScriptGlobalDocument
            {
                Name = entry.Script.Name,
                Sha256 = entry.Script.Sha256,
                TimeoutSeconds = entry.Timeout is { } timeout ? checked((int)(timeout.Ticks / TimeSpan.TicksPerSecond)) : null,
                InterpreterId = entry.Interpreter?.Value,
            })],
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, UserScriptSettingsJson.Default.UserScriptGlobalsDocument);
        return bytes.Length <= MaximumGlobalsBytes ? bytes
            : throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.TooLarge);
    }

    private static UserScriptStoreFailure? ValidateGlobals(ImmutableArray<UserScriptGlobalEntry> entries,
        ImmutableArray<UserScriptCatalogEntry> catalog, ImmutableArray<UserScriptInterpreter> interpreters)
    {
        if (entries.IsDefault)
        {
            return UserScriptStoreFailure.InvalidGlobals;
        }

        HashSet<UserScriptIdentity> seen = [];
        foreach (UserScriptGlobalEntry entry in entries)
        {
            if (entry is null || entry.Script is null)
            {
                return UserScriptStoreFailure.InvalidGlobals;
            }

            if (!seen.Add(entry.Script))
            {
                return UserScriptStoreFailure.DuplicateScript;
            }

            UserScriptCatalogEntry? imported = catalog.FirstOrDefault(item => item.Script == entry.Script);
            if (imported is null)
            {
                return UserScriptStoreFailure.NotFound;
            }

            if (entry.Timeout is { } timeout && (timeout.Ticks < TimeSpan.TicksPerSecond ||
                timeout.Ticks > UserScriptLimits.MaximumTimeoutSeconds * TimeSpan.TicksPerSecond ||
                timeout.Ticks % TimeSpan.TicksPerSecond != 0))
            {
                return UserScriptStoreFailure.InvalidTimeout;
            }

            if (entry.Interpreter is { } id)
            {
                UserScriptInterpreter? interpreter = interpreters.FirstOrDefault(item => item.Id == id);
                if (interpreter is null)
                {
                    return UserScriptStoreFailure.InterpreterNotFound;
                }

                if (interpreter.Language != imported.Language)
                {
                    return UserScriptStoreFailure.InterpreterLanguageMismatch;
                }
            }
        }

        return null;
    }
}
