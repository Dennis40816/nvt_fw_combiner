// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Owns verified read handles until launch custody is released.</summary>
internal sealed class StagedArtifactFileLease : IDisposable
{
    // Only the preparing host adds handles. Transfer hands the entire set to one invocation.
    private List<FileStream> _files = [];
    private ExternalStagingDirectory? _staging;

    internal StagedArtifactFileLease(ExternalStagingDirectory? staging = null)
    {
        _staging = staging?.Retain();
    }

    internal async ValueTask<bool> ProtectAsync(
        string path, ReadOnlyMemory<byte> expectedBytes, CancellationToken cancellationToken)
    {
        RegularFileGuard.RequirePath(path);
        FileStream stream = StagedArtifactFileVerifier.OpenRead(path);
        _files.Add(stream);
        RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, path);
        return await StagedArtifactFileVerifier.MatchesAsync(stream, expectedBytes, cancellationToken).ConfigureAwait(false);
    }

    internal StagedArtifactFileLease Transfer()
    {
        return new StagedArtifactFileLease
        {
            _files = Interlocked.Exchange(ref _files, []),
            _staging = Interlocked.Exchange(ref _staging, null),
        };
    }

    public void Dispose()
    {
        foreach (FileStream stream in Interlocked.Exchange(ref _files, []))
        {
            stream.Dispose();
        }

        Interlocked.Exchange(ref _staging, null)?.Dispose();
    }
}
