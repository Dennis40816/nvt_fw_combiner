// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcReload;

namespace NvtFwCombiner.Infrastructure.IcFiles;

internal enum BuiltInIcTreeRefusalCode
{
    MissingResource, ExtraResource, DuplicateName, CaseCollision, InvalidName,
    InvalidUtf8, FileTooLarge, TreeTooLarge, InvalidLock, HashMismatch,
    InvalidReceipt, ReadFailure, TreeDigestMismatch, UnsupportedLoaderVersion,
    ReceiptOrderMismatch, ReceiptLengthMismatch,
}

internal sealed record BuiltInIcTreeRefusal(
    BuiltInIcTreeRefusalCode Code, string Path, string? Expected = null, string? Actual = null);

internal sealed record BuiltInIcTreeCapture(
    IcTreeSourceIdentity Identity, ImmutableArray<IcFileSource> Files,
    ImmutableDictionary<string, string> FileHashes,
    ImmutableDictionary<string, string> LockedFileHashes,
    ImmutableDictionary<string, string> UnitHashes, long RawByteCount, string ReceiptSha256)
{
    internal int FileCount => Identity.FileCount;

    internal IEnumerable<IcFileSource> Sources => Files.Where(static source => source.Path != "ic-files.lock.yaml");

    internal IcTreeUpdateResult CreateSnapshot(IEnumerable<IcFileSource> userSources)
    {
        return IcTreeReloader.Create(Sources, userSources, UnitHashes, Identity);
    }
}

internal sealed record BuiltInIcTreeCaptureResult(
    BuiltInIcTreeCapture? Capture, BuiltInIcTreeRefusal? Refusal);

internal sealed record BuiltInIcResourceAccess(Func<string[]> Names, Func<string, Stream?> Open)
{
    internal Func<byte[], byte[]> HashTree { get; init; } = System.Security.Cryptography.SHA256.HashData;
}

internal sealed class BuiltInIcTreeCaptureException(
    BuiltInIcTreeRefusalCode code, string path, string? expected = null, string? actual = null)
    : Exception(code.ToString())
{
    internal BuiltInIcTreeRefusal Refusal { get; } = new(code, path, expected, actual);
}
