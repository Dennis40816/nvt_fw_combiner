// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptUserFolder
{
    // All reads/reservations are protected by the existing .user-scripts.lock.
    // Reserve before changing data: a crash can consume a number, never reuse one.
    internal async ValueTask<long> ReadRevisionAsync(CancellationToken cancellationToken)
    {
        string path = Path.Combine(Root, "script-revision.json");
        try
        {
            byte[] bytes = await ReadAsync(path, 1024, cancellationToken).ConfigureAwait(false);
            UserScriptRevisionDocument document = JsonSerializer.Deserialize(bytes,
                UserScriptSettingsJson.Default.UserScriptRevisionDocument) ?? throw new JsonException();
            return document.SchemaVersion == 1 && document.Revision > 0
                ? document.Revision : throw new StoreException(UserScriptStoreFailure.Unavailable);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return HasRevisionedContent()
                ? throw new StoreException(UserScriptStoreFailure.Unavailable)
                : 0;
        }
        catch (JsonException)
        {
            throw new StoreException(UserScriptStoreFailure.Unavailable);
        }
    }

    internal async ValueTask<long> AdvanceRevisionAsync(CancellationToken cancellationToken)
    {
        long current = await ReadRevisionAsync(cancellationToken).ConfigureAwait(false);
        if (current == long.MaxValue)
        {
            throw new StoreException(UserScriptStoreFailure.Unavailable);
        }

        long next = current + 1;
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new UserScriptRevisionDocument
        {
            SchemaVersion = 1,
            Revision = next,
        }, UserScriptSettingsJson.Default.UserScriptRevisionDocument);
        await WriteAsync(Path.Combine(Root, "script-revision.json"), bytes, false, cancellationToken).ConfigureAwait(false);
        return next;
    }

    internal void DeleteVersion(string path)
    {
        string relative = Path.GetRelativePath(Root, Path.GetFullPath(path));
        if (Path.IsPathRooted(relative) || relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new StoreException(UserScriptStoreFailure.UnsafePath);
        }

        RejectLinkedAncestors(path);
        RegularFileGuard.RequirePath(path);
        // The existing platform scope protects the version's parent through deletion.
        using IAtomicFileWriteScope custody = AtomicFileWriteScope.Open(path);
        RejectLinkedAncestors(path);
        RegularFileGuard.RequirePath(path);
        File.Delete(path);
    }

    internal static async ValueTask WriteGlobalsAsync(string path, ReadOnlyMemory<byte> bytes,
        Func<CancellationToken, ValueTask> beforeReplace, CancellationToken cancellationToken)
    {
        RejectLinkedAncestors(path);
        using IAtomicFileWriteScope scope = AtomicFileWriteScope.Open(path);
        await scope.WriteAsync(bytes, LocalFileWriteMode.ReplaceExisting, async token =>
        {
            await beforeReplace(token).ConfigureAwait(false);
            RejectLinkedAncestors(path);
        }, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed record UserScriptRevisionDocument
{
    public required int SchemaVersion { get; init; }
    public required long Revision { get; init; }
}

internal sealed record UserScriptGlobalsDocument
{
    public required int SchemaVersion { get; init; }
    public required UserScriptGlobalDocument[] Entries { get; init; }
}

internal sealed record UserScriptGlobalDocument
{
    public required string Name { get; init; }
    public required string Sha256 { get; init; }
    public required int? TimeoutSeconds { get; init; }
    public required string? InterpreterId { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false, WriteIndented = true)]
[JsonSerializable(typeof(UserScriptRevisionDocument))]
[JsonSerializable(typeof(UserScriptGlobalsDocument))]
internal sealed partial class UserScriptSettingsJson : JsonSerializerContext;
