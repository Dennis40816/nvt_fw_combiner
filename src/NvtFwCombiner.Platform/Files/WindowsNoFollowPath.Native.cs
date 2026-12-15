// Copyright (c) 2026. All rights reserved.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;

namespace NvtFwCombiner.Platform.Files;

internal static partial class WindowsNoFollowPath
{
    internal static int OpenRelative(
        SafeFileHandle parent,
        string name,
        bool directory,
        bool writableParent,
        bool allowWriteShare,
        bool allowDeleteShare,
        bool requestDeleteAccess,
        out SafeFileHandle handle)
    {
        uint access = (directory ? NativeMethods.ListDirectory : NativeMethods.GenericRead) |
            NativeMethods.ReadAttributes |
            NativeMethods.Synchronize;
        if (writableParent)
        {
            access |= NativeMethods.AddFile | NativeMethods.AddSubdirectory;
        }
        if (requestDeleteAccess)
        {
            access |= NativeMethods.Delete;
        }
        uint share = NativeMethods.ShareRead;
        if (allowWriteShare)
        {
            share |= NativeMethods.ShareWrite;
        }
        if (allowDeleteShare)
        {
            share |= NativeMethods.ShareDelete;
        }
        uint options = (directory ? NativeMethods.DirectoryFile : NativeMethods.NonDirectoryFile) |
            NativeMethods.SynchronousIoNonAlert |
            NativeMethods.OpenReparsePoint;
        return WindowsFileHandles.CreateRelative(parent, name, access, share, options, NativeMethods.FileOpen, out handle);
    }

    internal static bool RevalidateIdentities(
        IEnumerable<(string Path, SafeFileHandle Handle)> identities)
    {
        foreach ((string path, SafeFileHandle held) in identities)
        {
            bool directory = IsDirectory(held);
            using SafeFileHandle resolved = NativeMethods.CreateFile(
                $@"\\?\{path}",
                NativeMethods.ReadAttributes | NativeMethods.Synchronize,
                NativeMethods.ShareRead | NativeMethods.ShareWrite | NativeMethods.ShareDelete,
                0,
                NativeMethods.OpenExisting,
                (directory ? NativeMethods.BackupSemantics : 0) | NativeMethods.OpenReparsePoint,
                0);
            if (resolved.IsInvalid || !HasExpectedType(resolved, directory) ||
                !IsSameIdentity(held, resolved))
            {
                return false;
            }
        }
        return true;
    }

    internal static bool HasExpectedType(SafeFileHandle handle, bool directory)
    {
        return WindowsFileHandles.TryGetAttributes(handle, out FileAttributes attributes, out _) &&
            (attributes & FileAttributes.ReparsePoint) == 0 &&
            (attributes & FileAttributes.Directory) != 0 == directory;
    }

    internal static bool IsDirectory(SafeFileHandle handle)
    {
        return WindowsFileHandles.TryGetAttributes(handle, out FileAttributes attributes, out _) &&
            (attributes & FileAttributes.Directory) != 0;
    }

    internal static bool IsSameIdentity(SafeFileHandle left, SafeFileHandle right)
    {
        return WindowsFileHandles.TryGetIdentity(left, out WindowsStablePathIdentity leftIdentity, out _) &&
            WindowsFileHandles.TryGetIdentity(right, out WindowsStablePathIdentity rightIdentity, out _) &&
            leftIdentity == rightIdentity;
    }

    internal static partial class NativeMethods
    {
        internal const uint GenericRead = 0x80000000;
        internal const uint ReadData = 0x00000001;
        internal const uint WriteData = 0x00000002;
        internal const uint ListDirectory = 0x00000001;
        internal const uint AddFile = 0x00000002;
        internal const uint AddSubdirectory = 0x00000004;
        internal const uint ReadAttributes = 0x00000080;
        internal const uint WriteAttributes = 0x00000100;
        internal const uint Delete = 0x00010000;
        internal const uint Synchronize = 0x00100000;
        internal const uint ShareRead = 0x00000001;
        internal const uint ShareWrite = 0x00000002;
        internal const uint ShareDelete = 0x00000004;
        internal const uint OpenExisting = 3;
        internal const uint BackupSemantics = 0x02000000;
        internal const uint OpenReparsePoint = 0x00200000;
        internal const uint DirectoryFile = 0x00000001;
        internal const uint SynchronousIoNonAlert = 0x00000020;
        internal const uint NonDirectoryFile = 0x00000040;
        internal const uint WriteThrough = 0x00000002;
        internal const uint DeleteOnClose = 0x00001000;
        internal const uint FileOpen = 1;
        internal const uint FileCreate = 2;
        internal const uint FileOpenIf = 3;
        internal const int ErrorFileNotFound = 2;
        internal const int ErrorPathNotFound = 3;
        internal const int ErrorAccessDenied = 5;
        internal const int ErrorSharingViolation = 32;
        internal const int StatusSuccess = 0;
        internal const int StatusAccessDenied = unchecked((int)0xC0000022);
        internal const int StatusObjectNameInvalid = unchecked((int)0xC0000033);
        internal const int StatusObjectNameNotFound = unchecked((int)0xC0000034);
        internal const int StatusObjectNameCollision = unchecked((int)0xC0000035);
        internal const int StatusObjectPathInvalid = unchecked((int)0xC0000039);
        internal const int StatusObjectPathNotFound = unchecked((int)0xC000003A);
        internal const int StatusSharingViolation = unchecked((int)0xC0000043);
        internal const int StatusDeletePending = unchecked((int)0xC0000056);
        internal const int StatusNotADirectory = unchecked((int)0xC0000103);
        internal const int StatusFileIsADirectory = unchecked((int)0xC00000BA);
        internal const int StatusReparsePointEncountered = unchecked((int)0xC000050B);

        [StructLayout(LayoutKind.Sequential)]
        internal struct IoStatusBlock
        {
            internal nint Status;
            internal nuint Information;
        }

        [LibraryImport(
            "kernel32.dll",
            EntryPoint = "CreateFileW",
            SetLastError = true,
            StringMarshalling = StringMarshalling.Utf16)]
        internal static partial SafeFileHandle CreateFile(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            nint securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            nint templateFile);

        [LibraryImport("ntdll.dll")]
        internal static partial int NtSetInformationFile(
            SafeFileHandle fileHandle,
            out IoStatusBlock ioStatusBlock,
            nint fileInformation,
            uint length,
            int fileInformationClass);
    }
}
