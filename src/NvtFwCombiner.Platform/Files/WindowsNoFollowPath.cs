// Copyright (c) 2026. All rights reserved.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NvtFwCombiner.Platform.Files;

internal enum WindowsStableCustodyIssue
{
    None,
    InvalidPath,
    ReparsePoint,
    AccessDenied,
    Contended,
    Changed,
    Unavailable,
}
internal enum WindowsStableCustodyStage
{
    BeforeRootOpen,
    AfterMissingRootObservation,
    AfterTreeCaptured,
}
internal readonly record struct WindowsStablePathIdentity(
    ulong VolumeSerialNumber,
    ulong FileIdLow,
    ulong FileIdHigh);

/// <summary>Shares no-follow Windows opens and path identity checks without version-management policy.</summary>
internal static partial class WindowsNoFollowPath
{
    internal static StringComparer PathComparer => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Appends the held ancestors and root; the successful root is the last handle.</summary>
    internal static WindowsStableCustodyIssue TryOpenRoot(
        string rootPath,
        bool rootIsDirectory,
        bool writableParent,
        bool allowDeleteShare,
        List<SafeFileHandle> handles,
        List<(string Path, SafeFileHandle Handle)> identities,
        Action<WindowsStableCustodyStage>? testHook,
        out bool exactChildMissing)
    {
        exactChildMissing = false;
        string? parentPath = Path.GetDirectoryName(rootPath);
        string? volumeRoot = Path.GetPathRoot(rootPath);
        if (parentPath is null || volumeRoot is null ||
            PathComparer.Equals(
                Path.TrimEndingDirectorySeparator(rootPath),
                Path.TrimEndingDirectorySeparator(volumeRoot)))
        {
            return WindowsStableCustodyIssue.InvalidPath;
        }
        WindowsStableCustodyIssue ancestorIssue = OpenAncestorChain(
            volumeRoot,
            parentPath,
            handles,
            identities);
        if (ancestorIssue != WindowsStableCustodyIssue.None)
        {
            return ancestorIssue;
        }
        SafeFileHandle parentHandle = handles[^1];
        string rootName = Path.GetFileName(rootPath);
        testHook?.Invoke(WindowsStableCustodyStage.BeforeRootOpen);
        int rootStatus = OpenRelative(
            parentHandle,
            rootName,
            rootIsDirectory,
            writableParent: writableParent,
            allowWriteShare: writableParent,
            allowDeleteShare: allowDeleteShare,
            requestDeleteAccess: false,
            out SafeFileHandle rootHandle);
        if (IsExactChildMissingStatus(rootStatus))
        {
            rootHandle.Dispose();
            testHook?.Invoke(WindowsStableCustodyStage.AfterMissingRootObservation);
            int confirmedStatus = OpenRelative(
                parentHandle,
                rootName,
                rootIsDirectory,
                writableParent: writableParent,
                allowWriteShare: writableParent,
                allowDeleteShare: allowDeleteShare,
                requestDeleteAccess: false,
                out rootHandle);
            if (confirmedStatus == NativeMethods.StatusSuccess)
            {
                rootHandle.Dispose();
                return WindowsStableCustodyIssue.Changed;
            }
            if (IsExactChildMissingStatus(confirmedStatus))
            {
                rootHandle.Dispose();
                exactChildMissing = true;
                return WindowsStableCustodyIssue.Unavailable;
            }
            rootStatus = confirmedStatus;
        }
        if (rootStatus != NativeMethods.StatusSuccess)
        {
            rootHandle.Dispose();
            return MapStatus(rootStatus);
        }
        if (!HasExpectedType(rootHandle, rootIsDirectory))
        {
            rootHandle.Dispose();
            return WindowsStableCustodyIssue.ReparsePoint;
        }
        handles.Add(rootHandle);
        identities.Add((rootPath, rootHandle));
        return WindowsStableCustodyIssue.None;
    }

    /// <summary>The caller owns the appended handles, including partial acquisition on failure.</summary>
    internal static WindowsStableCustodyIssue OpenAncestorChain(
        string volumeRoot,
        string parentPath,
        List<SafeFileHandle> handles,
        List<(string Path, SafeFileHandle Handle)> identities)
    {
        SafeFileHandle volume = NativeMethods.CreateFile(
            volumeRoot,
            NativeMethods.ReadAttributes | NativeMethods.Synchronize,
            NativeMethods.ShareRead | NativeMethods.ShareWrite,
            0,
            NativeMethods.OpenExisting,
            NativeMethods.BackupSemantics | NativeMethods.OpenReparsePoint,
            0);
        if (volume.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            volume.Dispose();
            return MapWin32Error(error);
        }
        if (!HasExpectedType(volume, directory: true))
        {
            volume.Dispose();
            return WindowsStableCustodyIssue.ReparsePoint;
        }
        handles.Add(volume);
        identities.Add((volumeRoot, volume));
        SafeFileHandle parentHandle = volume;

        string relative = Path.GetRelativePath(volumeRoot, parentPath);
        if (relative == ".")
        {
            return WindowsStableCustodyIssue.None;
        }
        string current = volumeRoot;
        foreach (string component in relative.Split(Path.DirectorySeparatorChar))
        {
            int status = OpenRelative(
                parentHandle,
                component,
                directory: true,
                writableParent: false,
                allowWriteShare: true,
                allowDeleteShare: false,
                requestDeleteAccess: false,
                out SafeFileHandle handle);
            if (status != NativeMethods.StatusSuccess)
            {
                handle.Dispose();
                return MapStatus(status);
            }
            if (!HasExpectedType(handle, directory: true))
            {
                handle.Dispose();
                return WindowsStableCustodyIssue.ReparsePoint;
            }
            current = Path.Combine(current, component);
            handles.Add(handle);
            identities.Add((current, handle));
            parentHandle = handle;
        }
        return WindowsStableCustodyIssue.None;
    }

    internal static bool TryNormalizeAbsoluteLocalPath(string path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.StartsWith("\\\\", StringComparison.Ordinal) ||
            path.StartsWith("\\\\?\\", StringComparison.Ordinal) ||
            path.StartsWith("\\??\\", StringComparison.Ordinal))
        {
            return false;
        }
        try
        {
            normalized = Path.GetFullPath(path);
            string? root = Path.GetPathRoot(normalized);
            if (root is null ||
                PathComparer.Equals(
                    Path.TrimEndingDirectorySeparator(normalized),
                    Path.TrimEndingDirectorySeparator(root)))
            {
                normalized = string.Empty;
                return false;
            }
            if (OperatingSystem.IsWindows())
            {
                if (normalized.AsSpan(2).Contains(':') || new DriveInfo(root).DriveType != DriveType.Fixed)
                {
                    normalized = string.Empty;
                    return false;
                }
            }
            return true;
        }
        catch (Exception exception) when (exception is
            ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            normalized = string.Empty;
            return false;
        }
    }

    internal static bool IsSingleComponent(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            string.Equals(value, Path.GetFileName(value), StringComparison.Ordinal) &&
            value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    internal static WindowsStableCustodyIssue MapStatus(int status)
    {
        return status switch
        {
            NativeMethods.StatusAccessDenied => WindowsStableCustodyIssue.AccessDenied,
            NativeMethods.StatusSharingViolation => WindowsStableCustodyIssue.Contended,
            NativeMethods.StatusObjectNameCollision or NativeMethods.StatusDeletePending =>
                WindowsStableCustodyIssue.Changed,
            NativeMethods.StatusReparsePointEncountered or
            NativeMethods.StatusNotADirectory or
            NativeMethods.StatusFileIsADirectory => WindowsStableCustodyIssue.ReparsePoint,
            NativeMethods.StatusObjectNameInvalid => WindowsStableCustodyIssue.InvalidPath,
            NativeMethods.StatusObjectNameNotFound or NativeMethods.StatusObjectPathNotFound =>
                WindowsStableCustodyIssue.Unavailable,
            _ => WindowsStableCustodyIssue.Unavailable,
        };
    }

    internal static bool IsExactChildMissingStatus(int status)
    {
        return status is NativeMethods.StatusObjectNameNotFound or
            NativeMethods.StatusObjectPathNotFound;
    }

    internal static WindowsStableCustodyIssue MapWin32Error(int error)
    {
        return error switch
        {
            NativeMethods.ErrorAccessDenied => WindowsStableCustodyIssue.AccessDenied,
            NativeMethods.ErrorSharingViolation => WindowsStableCustodyIssue.Contended,
            NativeMethods.ErrorFileNotFound or NativeMethods.ErrorPathNotFound =>
                WindowsStableCustodyIssue.Unavailable,
            _ => WindowsStableCustodyIssue.Unavailable,
        };
    }

    internal static void DisposeHandles(IEnumerable<SafeFileHandle> handles)
    {
        foreach (SafeFileHandle handle in handles.Reverse())
        {
            handle.Dispose();
        }
    }

}
