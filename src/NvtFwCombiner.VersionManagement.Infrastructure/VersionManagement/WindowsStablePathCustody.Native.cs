using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using NvtFwCombiner.Platform.Files;
using static NvtFwCombiner.Platform.Files.WindowsNoFollowPath;
using NativeMethods = NvtFwCombiner.Platform.Files.WindowsNoFollowPath.NativeMethods;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal sealed partial class WindowsStablePathCustody
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "Successful ownership transfers into the result custody; failures dispose handles.")]
    private static partial WindowsStableCustodyResult TryAcquireWindows(
        string rootPath,
        string? relativeFileName,
        AcquisitionKind kind,
        Action<WindowsStableCustodyStage>? testHook,
        WindowsStableTreeLimits? treeLimits,
        CancellationToken cancellationToken)
    {
        var handles = new List<SafeFileHandle>();
        var files = new Dictionary<string, HeldEntry>(ManagedPathSafety.PathComparer);
        var topology = new Dictionary<string, string[]>(ManagedPathSafety.PathComparer);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string parentPath = Path.GetDirectoryName(rootPath)!;
            string rootName = Path.GetFileName(rootPath);
            bool rootIsDirectory = relativeFileName is null;
            List<(string Path, SafeFileHandle Handle)> identities = [];
            WindowsStableCustodyIssue rootIssue = TryOpenRoot(
                rootPath, rootIsDirectory,
                writableParent: kind == AcquisitionKind.WritableParent,
                allowDeleteShare: kind == AcquisitionKind.PromotableTree,
                handles, identities, testHook,
                out bool exactChildMissing);
            if (rootIssue != WindowsStableCustodyIssue.None)
            {
                DisposeHandles(handles);
                return exactChildMissing && kind == AcquisitionKind.SingleFile
                    ? WindowsStableCustodyResult.MissingExactChild()
                    : WindowsStableCustodyResult.Failure(rootIssue);
            }
            SafeFileHandle rootHandle = handles[^1];
            SafeFileHandle? rootDirectoryHandle = rootIsDirectory ? rootHandle : null;
            string custodyRoot = rootPath;
            if (kind == AcquisitionKind.SingleFile)
            {
                custodyRoot = parentPath;
                files.Add(NormalizeRelativeFile(rootName), new(rootPath, rootHandle));
            }
            else if (kind is AcquisitionKind.ImmutableTree or AcquisitionKind.PromotableTree)
            {
                if (treeLimits is not { } limits)
                {
                    DisposeHandles(handles);
                    return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Unavailable);
                }
                WindowsStableCustodyIssue treeIssue = CaptureTree(
                    rootPath,
                    rootHandle,
                    handles,
                    files,
                    identities,
                    topology,
                    limits,
                    deleteCapable: false,
                    cancellationToken);
                if (treeIssue != WindowsStableCustodyIssue.None)
                {
                    DisposeHandles(handles);
                    return WindowsStableCustodyResult.Failure(treeIssue);
                }
            }
            testHook?.Invoke(WindowsStableCustodyStage.AfterTreeCaptured);
            cancellationToken.ThrowIfCancellationRequested();
            if (!RevalidateIdentities(identities))
            {
                DisposeHandles(handles);
                return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Changed);
            }
            return new(
                new WindowsStablePathCustody(
                    custodyRoot,
                    rootDirectoryHandle,
                    handles,
                    files,
                    identities,
                    topology),
                WindowsStableCustodyIssue.None);
        }
        catch (OperationCanceledException)
        {
            DisposeHandles(handles);
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            DisposeHandles(handles);
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.AccessDenied);
        }
        catch (Exception exception) when (exception is
            IOException or NotSupportedException or ArgumentException)
        {
            DisposeHandles(handles);
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Unavailable);
        }
    }

    internal static SafeFileHandle Duplicate(SafeFileHandle source)
    {
        nint process = CustodyNativeMethods.GetCurrentProcess();
        if (!CustodyNativeMethods.DuplicateHandle(
                process,
                source,
                process,
                out SafeFileHandle duplicate,
                0,
                inheritHandle: false,
                CustodyNativeMethods.DuplicateSameAccess))
        {
            duplicate.Dispose();
            throw new IOException("Unable to duplicate stable file custody.");
        }
        return duplicate;
    }

    internal static bool MarkDeleteOnClose(SafeFileHandle handle)
    {
        var disposition = new CustodyNativeMethods.FileDispositionInfo { DeleteFile = 1 };
        return CustodyNativeMethods.SetFileInformationByHandle(
            handle,
            CustodyNativeMethods.FileDispositionInfoClass,
            in disposition,
            size: 1);
    }

    internal static int RenameRelative(
        SafeFileHandle source,
        SafeFileHandle destinationParent,
        string destinationName)
    {
        if (!IsSingleComponent(destinationName))
        {
            return NativeMethods.StatusObjectNameInvalid;
        }
        byte[] fileName = System.Text.Encoding.Unicode.GetBytes(destinationName);
        int nameOffset = GetRenameFileNameOffset(IntPtr.Size);
        nint buffer = Marshal.AllocHGlobal(checked(nameOffset + fileName.Length));
        try
        {
            if (IntPtr.Size == 8)
            {
                Marshal.WriteInt64(buffer, 0, 0);
            }
            else
            {
                Marshal.WriteInt32(buffer, 0, 0);
            }
            Marshal.WriteIntPtr(
                buffer,
                IntPtr.Size == 8 ? 8 : 4,
                destinationParent.DangerousGetHandle());
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 16 : 8, fileName.Length);
            Marshal.Copy(fileName, 0, buffer + nameOffset, fileName.Length);
            return NativeMethods.NtSetInformationFile(
                source,
                out _,
                buffer,
                checked((uint)(nameOffset + fileName.Length)),
                CustodyNativeMethods.FileRenameInformationClass);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    internal static int GetRenameFileNameOffset(int pointerSize)
    {
        return pointerSize switch
        {
            4 => 12,
            8 => 20,
            _ => throw new ArgumentOutOfRangeException(
                nameof(pointerSize),
                pointerSize,
                "FILE_RENAME_INFORMATION supports only 32-bit and 64-bit pointer layouts."),
        };
    }

    private static partial class CustodyNativeMethods
    {
        internal const uint DuplicateSameAccess = 0x00000002;
        internal const int FileDispositionInfoClass = 4;
        internal const int FileRenameInformationClass = 10;

        [StructLayout(LayoutKind.Sequential)]
        internal struct FileDispositionInfo
        {
            internal byte DeleteFile;
        }

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool SetFileInformationByHandle(
            SafeFileHandle file,
            int fileInformationClass,
            in FileDispositionInfo fileInformation,
            uint size);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool DuplicateHandle(
            nint sourceProcessHandle,
            SafeFileHandle sourceHandle,
            nint targetProcessHandle,
            out SafeFileHandle targetHandle,
            uint desiredAccess,
            [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
            uint options);

        [LibraryImport("kernel32.dll")]
        internal static partial nint GetCurrentProcess();
    }
}
