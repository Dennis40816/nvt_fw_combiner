// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

public sealed partial class UserScriptApprovalStore
{
    internal ValueTask<HashSet<string>> ReadHashesUnderLockAsync(CancellationToken cancellationToken)
    {
        return ReadHashesAsync(cancellationToken);
    }

    internal async ValueTask SetApprovalUnderLockAsync(HashSet<string> hashes, string hash, bool approved,
        CancellationToken cancellationToken)
    {
        bool changed = approved ? hashes.Add(hash) : hashes.Remove(hash);
        if (!changed)
        {
            return;
        }

        UserScriptApprovalDocument document = new()
        {
            SchemaVersion = 1,
            ApprovedSha256 = [.. hashes.Order(StringComparer.Ordinal)],
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, UserScriptApprovalJson.Default.UserScriptApprovalDocument);
        if (bytes.Length > UserScriptStorageLimits.MaximumApprovalBytes)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.TooLarge);
        }

        _ = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
        await UserScriptUserFolder.WriteAsync(Path.Combine(_folder.Root, "script-approvals.json"), bytes, false,
            cancellationToken).ConfigureAwait(false);
    }
}
