// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcReload;

namespace NvtFwCombiner.Infrastructure.IcFiles;

internal enum BuiltInIcTreeRefusalCode
{
    MissingResource, ExtraResource, DuplicateName, CaseCollision, InvalidName,
    InvalidUtf8, FileTooLarge, TreeTooLarge, InvalidLock, HashMismatch,
    InvalidReceipt, ReadFailure,
}

internal sealed record BuiltInIcTreeRefusal(BuiltInIcTreeRefusalCode Code, string Path);

internal sealed record BuiltInIcTreeCapture(
    IcTreeSourceIdentity Identity, ImmutableArray<IcFileSource> Files,
    ImmutableDictionary<string, string> FileHashes,
    ImmutableDictionary<string, string> LockedFileHashes,
    ImmutableDictionary<string, string> UnitHashes, long RawByteCount)
{
    internal IEnumerable<IcFileSource> Sources => Files.Where(static source => source.Path != "ic-files.lock.yaml");

    internal IcTreeUpdateResult CreateSnapshot(IEnumerable<IcFileSource> userSources)
    {
        return IcTreeReloader.Create(Sources, userSources, UnitHashes, Identity);
    }
}

internal sealed record BuiltInIcTreeCaptureResult(
    BuiltInIcTreeCapture? Capture, BuiltInIcTreeRefusal? Refusal);

internal sealed record BuiltInIcResourceAccess(Func<string[]> Names, Func<string, Stream?> Open);

internal sealed class BuiltInIcTreeCaptureException(BuiltInIcTreeRefusalCode code, string path)
    : Exception(code.ToString())
{
    internal BuiltInIcTreeRefusal Refusal { get; } = new(code, path);
}
