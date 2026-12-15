using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>Metadata-only physical identity using the neighbouring platform file primitives.</summary>
internal static partial class LocalFileIdentity
{
    internal static bool RefersToSameFile(string first, string second)
    {
        if (OperatingSystem.IsWindows())
        {
            using SafeFileHandle firstHandle = OpenWindowsIdentityHandle(first);
            if (firstHandle.IsInvalid)
            {
                return false;
            }
            using SafeFileHandle secondHandle = OpenWindowsIdentityHandle(second);
            return !secondHandle.IsInvalid && ReadWindowsIdentity(firstHandle) == ReadWindowsIdentity(secondHandle);
        }
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            (long Device, long Inode)? firstIdentity = Nvt.Core.Files.RegularFileGuard.ReadUnixIdentity(first);
            return firstIdentity.HasValue && firstIdentity == Nvt.Core.Files.RegularFileGuard.ReadUnixIdentity(second);
        }
        throw new PlatformNotSupportedException("Local file identity requires Windows, Linux, or macOS.");
    }

    private static SafeFileHandle OpenWindowsIdentityHandle(string path)
    {
        SafeFileHandle handle = WindowsFileHandles.OpenIdentityHandle(path, out int error);
        if (!handle.IsInvalid || error is 2 or 3)
        {
            return handle;
        }
        handle.Dispose();
        throw new IOException($"Cannot open file identity for '{path}'.", new Win32Exception(error));
    }

    private static WindowsStablePathIdentity ReadWindowsIdentity(SafeFileHandle handle)
    {
        if (WindowsFileHandles.TryGetIdentity(handle, out WindowsStablePathIdentity identity, out int error))
        {
            return identity;
        }

        if (error is not (1 or 50 or 87 or 120 or 124))
        {
            throw new IOException("Cannot verify local file identity.", new Win32Exception(error));
        }

        // Older Windows/filesystems may not implement FileIdInfo. The complete legacy
        // structure carries the volume serial and 64-bit file index.
        return WindowsGetFileInformationByHandle(handle, out WindowsByHandleFileInformation legacy) == 0
            ? throw new IOException("Cannot verify local file identity.",
                new Win32Exception(Marshal.GetLastPInvokeError()))
            : new WindowsStablePathIdentity(legacy.VolumeSerialNumber,
                ((ulong)legacy.FileIndexHigh << 32) | legacy.FileIndexLow, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowsByHandleFileInformation
    {
        internal uint FileAttributes;
        internal uint CreationTimeLow;
        internal uint CreationTimeHigh;
        internal uint LastAccessTimeLow;
        internal uint LastAccessTimeHigh;
        internal uint LastWriteTimeLow;
        internal uint LastWriteTimeHigh;
        internal uint VolumeSerialNumber;
        internal uint FileSizeHigh;
        internal uint FileSizeLow;
        internal uint NumberOfLinks;
        internal uint FileIndexHigh;
        internal uint FileIndexLow;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetFileInformationByHandle", SetLastError = true)]
    private static partial int WindowsGetFileInformationByHandle(
        SafeFileHandle handle, out WindowsByHandleFileInformation identity);
}
