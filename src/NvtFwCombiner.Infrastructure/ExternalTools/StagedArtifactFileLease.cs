// Copyright (c) 2026. All rights reserved.

using Microsoft.Win32.SafeHandles;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Platform.Files;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Owns verified read handles until launch custody is released.</summary>
internal sealed class StagedArtifactFileLease : IDisposable
{
    // Only the preparing host adds handles. Transfer hands the entire set to one invocation.
    private List<(FileStream Stream, SafeFileHandle[] Ancestors)> _files = [];
    private ExternalStagingDirectory? _staging;

    internal StagedArtifactFileLease(ExternalStagingDirectory? staging = null)
    {
        _staging = staging?.Retain();
    }

    internal async ValueTask<bool> ProtectAsync(
        string path, ReadOnlyMemory<byte> expectedBytes, CancellationToken cancellationToken,
        Action? beforeRootOpen = null)
    {
        RegularFileGuard.RequirePath(path);
        (FileStream Stream, SafeFileHandle[] Ancestors)? opened;
        if (OperatingSystem.IsWindows())
        {
            opened = OpenWindowsFile(path, beforeRootOpen);
            if (opened is null)
            {
                return false;
            }
        }
        else
        {
            beforeRootOpen?.Invoke();
            opened = (StagedArtifactFileVerifier.OpenRead(path), []);
        }

        _files.Add(opened.Value);
        FileStream stream = opened.Value.Stream;
        RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, path);
        return await StagedArtifactFileVerifier.MatchesAsync(stream, expectedBytes, cancellationToken).ConfigureAwait(false);
    }

    private static (FileStream Stream, SafeFileHandle[] Ancestors)? OpenWindowsFile(
        string path, Action? beforeRootOpen)
    {
        if (!WindowsNoFollowPath.TryNormalizeAbsoluteLocalPath(path, out string normalized))
        {
            return null;
        }

        List<SafeFileHandle> handles = [];
        List<(string Path, SafeFileHandle Handle)> identities = [];
        try
        {
            WindowsStableCustodyIssue issue = WindowsNoFollowPath.TryOpenRoot(
                normalized, rootIsDirectory: false, writableParent: false, allowDeleteShare: false,
                handles, identities,
                stage =>
                {
                    if (stage == WindowsStableCustodyStage.BeforeRootOpen)
                    {
                        beforeRootOpen?.Invoke();
                    }
                },
                out _);
            if (issue != WindowsStableCustodyIssue.None ||
                !WindowsNoFollowPath.RevalidateIdentities(identities))
            {
                return null;
            }

            SafeFileHandle[] ancestors = [.. handles.Take(handles.Count - 1)];
            FileStream stream = new(handles[^1], FileAccess.Read);
            handles.Clear();
            return (stream, ancestors);
        }
        finally
        {
            WindowsNoFollowPath.DisposeHandles(handles);
        }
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
        foreach ((FileStream stream, SafeFileHandle[] ancestors) in Interlocked.Exchange(ref _files, []))
        {
            stream.Dispose();
            WindowsNoFollowPath.DisposeHandles(ancestors);
        }

        Interlocked.Exchange(ref _staging, null)?.Dispose();
    }
}
