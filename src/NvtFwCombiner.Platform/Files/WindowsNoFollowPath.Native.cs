// Copyright (c) 2026. All rights reserved.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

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
        return CreateRelative(parent, name, access, share, options, NativeMethods.FileOpen, out handle);
    }

    internal static int CreateRelative(
        SafeFileHandle parent,
        string name,
        uint desiredAccess,
        uint shareAccess,
        uint createOptions,
        uint createDisposition,
        out SafeFileHandle handle)
    {
        if (!IsSingleComponent(name))
        {
            handle = new SafeFileHandle(IntPtr.Zero, ownsHandle: true);
            return NativeMethods.StatusObjectNameInvalid;
        }
        nint nameBuffer = Marshal.StringToHGlobalUni(name);
        nint unicodeBuffer = Marshal.AllocHGlobal(Marshal.SizeOf<NativeMethods.UnicodeString>());
        try
        {
            NativeMethods.UnicodeString unicode = new()
            {
                Length = checked((ushort)(name.Length * sizeof(char))),
                MaximumLength = checked((ushort)(name.Length * sizeof(char))),
                Buffer = nameBuffer,
            };
            Marshal.StructureToPtr(unicode, unicodeBuffer, fDeleteOld: false);
            NativeMethods.ObjectAttributes attributes = new()
            {
                Length = checked((uint)Marshal.SizeOf<NativeMethods.ObjectAttributes>()),
                RootDirectory = parent.DangerousGetHandle(),
                ObjectName = unicodeBuffer,
                Attributes = NativeMethods.ObjectCaseInsensitive | NativeMethods.ObjectDontReparse,
            };
            return NativeMethods.NtCreateFile(
                out handle,
                desiredAccess,
                in attributes,
                out _,
                0,
                NativeMethods.NormalAttribute,
                shareAccess,
                createDisposition,
                createOptions,
                0,
                0);
        }
        finally
        {
            Marshal.FreeHGlobal(unicodeBuffer);
            Marshal.FreeHGlobal(nameBuffer);
        }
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
        return TryGetAttributes(handle, out NativeMethods.FileAttributeTagInfo attributes) &&
            (attributes.FileAttributes & NativeMethods.ReparsePointAttribute) == 0 &&
            (attributes.FileAttributes & NativeMethods.DirectoryAttribute) != 0 == directory;
    }

    internal static bool IsDirectory(SafeFileHandle handle)
    {
        return TryGetAttributes(handle, out NativeMethods.FileAttributeTagInfo attributes) &&
            (attributes.FileAttributes & NativeMethods.DirectoryAttribute) != 0;
    }

    internal static bool TryGetAttributes(
        SafeFileHandle handle,
        out NativeMethods.FileAttributeTagInfo attributes)
    {
        return NativeMethods.GetFileInformationByHandleEx(
            handle,
            NativeMethods.FileAttributeTagInfoClass,
            out attributes,
            checked((uint)Marshal.SizeOf<NativeMethods.FileAttributeTagInfo>()));
    }

    internal static bool IsSameIdentity(SafeFileHandle left, SafeFileHandle right)
    {
        return TryGetIdentity(left, out WindowsStablePathIdentity leftIdentity) &&
            TryGetIdentity(right, out WindowsStablePathIdentity rightIdentity) &&
            leftIdentity == rightIdentity;
    }

    internal static bool TryGetIdentity(
        SafeFileHandle handle,
        out WindowsStablePathIdentity identity)
    {
        bool success = NativeMethods.GetFileIdentityByHandle(
            handle,
            NativeMethods.FileIdInfoClass,
            out NativeMethods.FileIdInfo native,
            checked((uint)Marshal.SizeOf<NativeMethods.FileIdInfo>()));
        identity = success
            ? new(native.VolumeSerialNumber, native.FileIdLow, native.FileIdHigh)
            : default;
        return success;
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
        internal const uint NormalAttribute = 0x00000080;
        internal const uint DirectoryFile = 0x00000001;
        internal const uint SynchronousIoNonAlert = 0x00000020;
        internal const uint NonDirectoryFile = 0x00000040;
        internal const uint WriteThrough = 0x00000002;
        internal const uint DeleteOnClose = 0x00001000;
        internal const uint DirectoryAttribute = 0x00000010;
        internal const uint ReparsePointAttribute = 0x00000400;
        internal const uint FileOpen = 1;
        internal const uint FileCreate = 2;
        internal const uint FileOpenIf = 3;
        internal const uint ObjectCaseInsensitive = 0x00000040;
        internal const uint ObjectDontReparse = 0x00001000;
        internal const int FileAttributeTagInfoClass = 9;
        internal const int FileIdInfoClass = 18;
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
        internal struct UnicodeString
        {
            internal ushort Length;
            internal ushort MaximumLength;
            internal nint Buffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct ObjectAttributes
        {
            internal uint Length;
            internal nint RootDirectory;
            internal nint ObjectName;
            internal uint Attributes;
            internal nint SecurityDescriptor;
            internal nint SecurityQualityOfService;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct IoStatusBlock
        {
            internal nint Status;
            internal nuint Information;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct FileAttributeTagInfo
        {
            internal uint FileAttributes;
            internal uint ReparseTag;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct FileIdInfo
        {
            internal ulong VolumeSerialNumber;
            internal ulong FileIdLow;
            internal ulong FileIdHigh;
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
        internal static partial int NtCreateFile(
            out SafeFileHandle fileHandle,
            uint desiredAccess,
            in ObjectAttributes objectAttributes,
            out IoStatusBlock ioStatusBlock,
            nint allocationSize,
            uint fileAttributes,
            uint shareAccess,
            uint createDisposition,
            uint createOptions,
            nint eaBuffer,
            uint eaLength);

        [LibraryImport("ntdll.dll")]
        internal static partial int NtSetInformationFile(
            SafeFileHandle fileHandle,
            out IoStatusBlock ioStatusBlock,
            nint fileInformation,
            uint length,
            int fileInformationClass);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetFileInformationByHandleEx(
            SafeFileHandle file,
            int fileInformationClass,
            out FileAttributeTagInfo fileInformation,
            uint bufferSize);

        [LibraryImport(
            "kernel32.dll",
            EntryPoint = "GetFileInformationByHandleEx",
            SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool GetFileIdentityByHandle(
            SafeFileHandle file,
            int fileInformationClass,
            out FileIdInfo fileInformation,
            uint bufferSize);

    }
}
