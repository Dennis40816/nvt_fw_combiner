using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using NvtFwCombiner.Platform.Processes;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Owns managed child-process mechanics without owning startup or termination policy.</summary>
internal static class ManagedProcessTransport
{
    internal static Process? StartContained(
        ProcessStartInfo startInfo,
        IReadOnlyList<ProcessInheritedHandle> inheritedHandles,
        Func<bool> validateImmediatelyBeforeStart)
    {
        return ProcessLaunchGate.StartContained(startInfo, inheritedHandles, validateImmediatelyBeforeStart);
    }

    internal static void DisposeLocalClientHandle(AnonymousPipeServerStream pipe)
    {
        try
        {
            pipe.DisposeLocalCopyOfClientHandle();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
        }
    }

    internal static void DisposeProcess(Process? process, bool ignoreExpectedErrors)
    {
        try
        {
            process?.Dispose();
        }
        catch (Exception exception) when (
            ignoreExpectedErrors && (exception is InvalidOperationException or Win32Exception))
        {
        }
    }
}
