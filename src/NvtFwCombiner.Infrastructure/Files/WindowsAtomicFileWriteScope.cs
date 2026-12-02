using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>
/// Holds a verified Windows parent handle and an undeletable handle-relative
/// anchor so string-based staging cannot be redirected by rename or reparse.
/// </summary>
internal sealed partial class WindowsAtomicFileWriteScope : IAtomicFileWriteScope
{
    private const int SharingViolation = 32;
    private const int StatusReparsePointEncountered = unchecked((int)0xC000050B);
    // HRESULT_FROM_WIN32(ERROR_REPARSE_POINT_ENCOUNTERED, 4395).
    private const int ErrorReparsePointEncountered = unchecked((int)0x8007112B);
    private const uint DirectoryAccess = 0x000000A3;
    private const uint DeleteAccess = 0x00010000;
    private const uint SynchronizeAccess = 0x00100000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint FileShareDelete = 0x00000004;
    private const uint OpenExisting = 3;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint ObjectCaseInsensitive = 0x00000040;
    private const uint ObjectDoNotReparse = 0x00001000;
    private const uint FileCreate = 2;
    private const uint FileSynchronousIoNonAlert = 0x00000020;
    private const uint FileNonDirectoryFile = 0x00000040;
    private const uint FileDeleteOnClose = 0x00001000;
    private const uint FileAttributeReparsePoint = 0x00000400;
    private const int FileAttributeTagInfoClass = 9;
    private readonly SafeFileHandle _anchorHandle;
    private readonly SafeFileHandle _directoryHandle;
    private readonly string _destinationPath;

    private WindowsAtomicFileWriteScope(
        string destinationPath,
        SafeFileHandle directoryHandle,
        SafeFileHandle anchorHandle)
    {
        _destinationPath = destinationPath;
        _directoryHandle = directoryHandle;
        _anchorHandle = anchorHandle;
    }

    internal static WindowsAtomicFileWriteScope Open(string destinationPath)
    {
        string fullPath = Path.GetFullPath(destinationPath);
        string? directoryPath = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new DirectoryNotFoundException(
                $"Local file target directory was not found: {directoryPath}");
        }

        SafeFileHandle directoryHandle = OpenDirectory(directoryPath);
        SafeFileHandle? anchorHandle = null;
        try
        {
            RequireExactDirectory(directoryHandle, directoryPath);
            anchorHandle = CreateAnchor(
                directoryHandle,
                AtomicFileWriteScope.SiblingName(Path.GetFileName(fullPath), AtomicFileWriteScope.LeaseSuffix));
            RequireExactDirectory(directoryHandle, directoryPath);
            return new WindowsAtomicFileWriteScope(
                fullPath,
                directoryHandle,
                anchorHandle);
        }
        catch
        {
            anchorHandle?.Dispose();
            directoryHandle.Dispose();
            throw;
        }
    }

    internal static bool HasExactDirectoryPath(string directoryPath)
    {
        using SafeFileHandle handle = OpenDirectory(directoryPath, desiredAccess: 0);
        try
        {
            RequireExactDirectory(handle, directoryPath);
            return true;
        }
        catch (IOException exception) when (exception.HResult == ErrorReparsePointEncountered)
        {
            return false;
        }
    }

    public ValueTask WriteAsync(
        ReadOnlyMemory<byte> documentBytes,
        CancellationToken cancellationToken)
    {
        return WriteCoreAsync(documentBytes, mode: null, cancellationToken);
    }

    public ValueTask WriteAsync(
        ReadOnlyMemory<byte> documentBytes,
        LocalFileWriteMode mode,
        CancellationToken cancellationToken)
    {
        return WriteCoreAsync(documentBytes, mode, cancellationToken);
    }

    public ValueTask WriteAsync(
        ReadOnlyMemory<byte> documentBytes,
        LocalFileWriteMode mode,
        Func<CancellationToken, ValueTask> beforeReplace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(beforeReplace);
        return WriteCoreAsync(documentBytes, mode, cancellationToken, beforeReplace);
    }

    private async ValueTask WriteCoreAsync(
        ReadOnlyMemory<byte> documentBytes,
        LocalFileWriteMode? mode,
        CancellationToken cancellationToken,
        Func<CancellationToken, ValueTask>? beforeReplace = null)
    {
        string directory = Path.GetDirectoryName(_destinationPath)!;
        RequireExactDirectory(_directoryHandle, directory);
        string tempPath = Path.Combine(
            directory,
            AtomicFileWriteScope.SiblingName(Path.GetFileName(_destinationPath), AtomicFileWriteScope.TemporarySuffix));
        try
        {
            await using (var stream = new FileStream(
                             tempPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 131_072,
                             FileOptions.Asynchronous |
                             FileOptions.SequentialScan |
                             FileOptions.WriteThrough))
            {
                await stream.WriteAsync(documentBytes, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            RequireExactDirectory(_directoryHandle, directory);
            if (beforeReplace is not null)
            {
                await beforeReplace(cancellationToken).ConfigureAwait(false);
                RequireExactDirectory(_directoryHandle, directory);
            }

            // Explicit write options add the cancellation boundary; legacy callers retain their promotion behavior.
            if (mode.HasValue) { cancellationToken.ThrowIfCancellationRequested(); }
            if (mode == LocalFileWriteMode.CreateNew)
            {
                File.Move(tempPath, _destinationPath, overwrite: false);
            }
            else if (File.Exists(_destinationPath))
            {
                try
                {
                    File.Replace(tempPath, _destinationPath, destinationBackupFileName: null);
                }
                catch (IOException exception) when ((exception.HResult & 0xFFFF) == SharingViolation)
                {
                    throw new UnauthorizedAccessException(exception.Message, exception);
                }
            }
            else
            {
                File.Move(tempPath, _destinationPath);
            }
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }
    }

    public void Dispose()
    {
        _anchorHandle.Dispose();
        _directoryHandle.Dispose();
    }

    private static SafeFileHandle OpenDirectory(string directoryPath, uint desiredAccess = DirectoryAccess)
    {
        SafeFileHandle handle = WindowsCreateFile(
            directoryPath,
            desiredAccess,
            FileShareRead | FileShareWrite | FileShareDelete,
            0,
            OpenExisting,
            FileFlagBackupSemantics | FileFlagOpenReparsePoint,
            0);
        if (!handle.IsInvalid)
        {
            return handle;
        }

        int nativeError = Marshal.GetLastPInvokeError();
        handle.Dispose();
        throw new IOException(
            $"Could not open local file directory '{directoryPath}' (native error {nativeError}).",
            new Win32Exception(nativeError));
    }

    private static SafeFileHandle CreateAnchor(
        SafeFileHandle directoryHandle,
        string fileName)
    {
        nint nameBuffer = Marshal.StringToHGlobalUni(fileName);
        nint unicodeStringPointer = 0;
        try
        {
            var unicodeString = new UnicodeString(
                checked((ushort)(fileName.Length * sizeof(char))),
                checked((ushort)((fileName.Length + 1) * sizeof(char))),
                nameBuffer);
            unicodeStringPointer = Marshal.AllocHGlobal(
                Marshal.SizeOf<UnicodeString>());
            Marshal.StructureToPtr(
                unicodeString,
                unicodeStringPointer,
                fDeleteOld: false);
            var attributes = new ObjectAttributes(
                Marshal.SizeOf<ObjectAttributes>(),
                directoryHandle.DangerousGetHandle(),
                unicodeStringPointer,
                ObjectCaseInsensitive | ObjectDoNotReparse,
                0,
                0);
            int status = WindowsNtCreateFile(
                out SafeFileHandle anchorHandle,
                DeleteAccess | SynchronizeAccess,
                ref attributes,
                out _,
                0,
                0,
                FileShareRead | FileShareWrite,
                FileCreate,
                FileFlagOpenReparsePoint |
                FileDeleteOnClose |
                FileNonDirectoryFile |
                FileSynchronousIoNonAlert,
                0,
                0);
            if (status == 0 && !anchorHandle.IsInvalid)
            {
                return anchorHandle;
            }

            anchorHandle.Dispose();
            throw AnchorFailureForStatus(status);
        }
        finally
        {
            if (unicodeStringPointer != 0)
            {
                Marshal.FreeHGlobal(unicodeStringPointer);
            }

            Marshal.FreeHGlobal(nameBuffer);
        }
    }

    internal static IOException AnchorFailureForStatus(int status)
    {
        string message = $"Could not anchor local file directory (NTSTATUS 0x{status:X8}).";
        return status == StatusReparsePointEncountered
            ? new IOException(message, ErrorReparsePointEncountered)
            : new IOException(message, new Win32Exception(status switch
            {
                unchecked((int)0xC0000022) => 5,
                unchecked((int)0xC000007F) => 112,
                unchecked((int)0xC0000106) => 206,
                unchecked((int)0xC000003A) => 3,
                unchecked((int)0xC0000034) => 2,
                _ => 0,
            }));
    }

    private static unsafe void RequireExactDirectory(
        SafeFileHandle directoryHandle,
        string expectedPath)
    {
        var attributes = new FileAttributeTagInfo();
        if (WindowsGetFileInformationByHandleEx(
                directoryHandle,
                FileAttributeTagInfoClass,
                out attributes,
                (uint)Marshal.SizeOf<FileAttributeTagInfo>()) == 0)
        {
            throw NativeInspectionFailure(expectedPath);
        }

        if ((attributes.FileAttributes & FileAttributeReparsePoint) != 0)
        {
            throw new IOException(
                "Local file target directories cannot be reparse points.",
                ErrorReparsePointEncountered);
        }

        const int maximumPathLength = 32_768;
        char* buffer = stackalloc char[maximumPathLength];
        uint length = WindowsGetFinalPathNameByHandle(
            directoryHandle,
            buffer,
            maximumPathLength,
            0);
        if (length is 0 or >= maximumPathLength)
        {
            throw NativeInspectionFailure(expectedPath);
        }

        string actualPath = NormalizeWindowsHandlePath(
            new string(buffer, 0, checked((int)length)));
        if (!StringComparer.OrdinalIgnoreCase.Equals(
                Path.GetFullPath(expectedPath),
                Path.GetFullPath(actualPath)))
        {
            throw new IOException(
                "Local file target directory changed during secure open.",
                ErrorReparsePointEncountered);
        }
    }

    private static string NormalizeWindowsHandlePath(string path)
    {
        const string uncPrefix = @"\\?\UNC\";
        const string devicePrefix = @"\\?\";
        return path.StartsWith(uncPrefix, StringComparison.OrdinalIgnoreCase)
            ? @"\\" + path[uncPrefix.Length..]
            : path.StartsWith(devicePrefix, StringComparison.OrdinalIgnoreCase)
                ? path[devicePrefix.Length..]
                : path;
    }

    private static IOException NativeInspectionFailure(string path)
    {
        int nativeError = Marshal.GetLastPInvokeError();
        return new IOException(
            $"Could not inspect local file directory '{path}' (native error {nativeError}).",
            new Win32Exception(nativeError));
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct UnicodeString(
        ushort Length,
        ushort MaximumLength,
        nint Buffer);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ObjectAttributes(
        int Length,
        nint RootDirectory,
        nint ObjectName,
        uint Attributes,
        nint SecurityDescriptor,
        nint SecurityQualityOfService);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct IoStatusBlock(
        nint Status,
        nint Information);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileAttributeTagInfo
    {
        internal uint FileAttributes;
        internal uint ReparseTag;
    }

    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "CreateFileW",
        StringMarshalling = StringMarshalling.Utf16,
        SetLastError = true)]
    private static partial SafeFileHandle WindowsCreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        nint securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        nint templateFile);

    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "GetFileInformationByHandleEx",
        SetLastError = true)]
    private static partial int WindowsGetFileInformationByHandleEx(
        SafeFileHandle fileHandle,
        int fileInformationClass,
        out FileAttributeTagInfo fileInformation,
        uint bufferSize);

    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "GetFinalPathNameByHandleW",
        SetLastError = true)]
    private static unsafe partial uint WindowsGetFinalPathNameByHandle(
        SafeFileHandle fileHandle,
        char* filePath,
        uint filePathLength,
        uint flags);

    [LibraryImport("ntdll.dll", EntryPoint = "NtCreateFile")]
    private static partial int WindowsNtCreateFile(
        out SafeFileHandle fileHandle,
        uint desiredAccess,
        ref ObjectAttributes objectAttributes,
        out IoStatusBlock ioStatusBlock,
        nint allocationSize,
        uint fileAttributes,
        uint shareAccess,
        uint createDisposition,
        uint createOptions,
        nint extendedAttributes,
        uint extendedAttributesLength);
}
