using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Launcher.Repository;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Platform.Files;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Parent-acquired start lease plus named Windows job for one managed process tree.</summary>
internal sealed partial class ManagedProcessLifetimeLease : IDisposable
{
    internal const string JobNamePrefix = @"Local\NvtFwCombiner.ManagedTree";
    internal const string ContextEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_CONTEXT";
    internal const string HandleEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_HANDLE";
    internal const string JobEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_JOB";
    internal const string StatePathEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_STATE_PATH";
    internal const string KindEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_KIND";
    internal const string ApplicationSuffix = ".application-lifetime.v1.lock";
    internal const string LauncherSuffix = ".launcher-lifetime.v1.lock";
    internal const string BootstrapSuffix = ".bootstrap-lifetime.v1.lock";
    private const string ContextVersion = "v1";
    private const uint HandleFlagInherit = 1;

    private readonly SafeFileHandle _job;
    private readonly FileStream _stream;
    private readonly string _statePath;
    private readonly ManagedProcessLifetimeKind _kind;

    private ManagedProcessLifetimeLease(
        FileStream stream,
        SafeFileHandle job,
        string jobName,
        string statePath,
        ManagedProcessLifetimeKind kind)
    {
        _stream = stream;
        _job = job;
        JobName = jobName;
        _statePath = statePath;
        _kind = kind;
    }

    internal string InheritedHandle => _stream.SafeFileHandle.DangerousGetHandle()
        .ToInt64()
        .ToString(CultureInfo.InvariantCulture);
    internal IntPtr InheritedHandleValue => _stream.SafeFileHandle.DangerousGetHandle();
    internal string JobName { get; }

    internal void ApplyInheritedContext(ProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        startInfo.Environment[ContextEnvironment] = ContextVersion;
        startInfo.Environment[HandleEnvironment] = InheritedHandle;
        startInfo.Environment[JobEnvironment] = JobName;
        startInfo.Environment[StatePathEnvironment] = _statePath;
        startInfo.Environment[KindEnvironment] = _kind.ToString();
    }

    internal static ManagedProcessLifetimeLease? TryAcquire(
        string statePath,
        ManagedProcessLifetimeKind kind)
    {
        _ = Acquire(statePath, kind, out ManagedProcessLifetimeLease? lease);
        return lease;
    }

    internal static ManagedProcessLifetimeLease? TryAcquire(string statePath, string suffix)
    {
        _ = Acquire(statePath, suffix, out ManagedProcessLifetimeLease? lease);
        return lease;
    }

    internal static ManagedProcessLifetimeLeaseAcquisitionOutcome Acquire(
        string statePath,
        ManagedProcessLifetimeKind kind,
        out ManagedProcessLifetimeLease? lease)
    {
        return Acquire(statePath, GetSuffix(kind), out lease);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification =
        "Successful lifetime ownership transfers through the acquisition out parameter.")]
    private static ManagedProcessLifetimeLeaseAcquisitionOutcome Acquire(
        string statePath,
        string suffix,
        out ManagedProcessLifetimeLease? lease)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(suffix);
        lease = null;
        if (!OperatingSystem.IsWindows())
        {
            return ManagedProcessLifetimeLeaseAcquisitionOutcome.Unavailable;
        }
        FileStream? stream = null;
        SafeFileHandle? job = null;
        try
        {
            string normalizedStatePath = Path.GetFullPath(statePath);
            string path = normalizedStatePath + suffix;
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path) ??
                throw new ArgumentException("Lifetime lease has no parent directory.", nameof(statePath)));
            stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            _ = SetHandleInformation(
                    stream.SafeFileHandle.DangerousGetHandle(),
                    HandleFlagInherit,
                    flags: 0)
                ? true
                : throw new Win32Exception(Marshal.GetLastPInvokeError());
            ManagedProcessLifetimeKind kind = GetKind(suffix);
            string jobName = kind == ManagedProcessLifetimeKind.Bootstrap
                ? GetBootstrapInvocationJobName(statePath, suffix)
                : GetJobName(statePath, suffix);
            job = OpenOrCreateJob(jobName);
            if (job is null)
            {
                return ManagedProcessLifetimeLeaseAcquisitionOutcome.Unavailable;
            }
            lease = new ManagedProcessLifetimeLease(
                stream,
                job,
                jobName,
                normalizedStatePath,
                kind);
            stream = null;
            job = null;
            return ManagedProcessLifetimeLeaseAcquisitionOutcome.Acquired;
        }
        catch (IOException exception) when ((exception.HResult & 0xffff) is 32 or 33)
        {
            return ManagedProcessLifetimeLeaseAcquisitionOutcome.Busy;
        }
        catch (Exception exception) when (exception is
            IOException or UnauthorizedAccessException or Win32Exception)
        {
            return ManagedProcessLifetimeLeaseAcquisitionOutcome.Unavailable;
        }
        finally
        {
            stream?.Dispose();
            job?.Dispose();
        }
    }

    internal static ManagedProcessLifetimeStatus GetStatus(string statePath, string suffix)
    {
        if (!OperatingSystem.IsWindows())
        {
            return ManagedProcessLifetimeStatus.Unavailable;
        }
        ManagedProcessLifetimeStatus lease = GetLeaseStatus(statePath, suffix);
        if (GetKind(suffix) == ManagedProcessLifetimeKind.Bootstrap)
        {
            return lease;
        }
        ManagedProcessLifetimeStatus tree = GetTreeStatus(GetJobName(statePath, suffix));
        return lease == ManagedProcessLifetimeStatus.Active || tree == ManagedProcessLifetimeStatus.Active
            ? ManagedProcessLifetimeStatus.Active
            : lease == ManagedProcessLifetimeStatus.Unavailable || tree == ManagedProcessLifetimeStatus.Unavailable
                ? ManagedProcessLifetimeStatus.Unavailable
                : ManagedProcessLifetimeStatus.Exited;
    }

    internal static ManagedProcessLifetimeStatus GetStatus(
        string statePath,
        ManagedProcessLifetimeKind kind)
    {
        return GetStatus(statePath, GetSuffix(kind));
    }

    internal bool TerminateTreeAndConfirmEmpty(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        if (!TerminateJobObject(_job.DangerousGetHandle(), exitCode: 1))
        {
            return false;
        }
        long deadline = Environment.TickCount64 + checked((long)Math.Ceiling(timeout.TotalMilliseconds));
        while (Environment.TickCount64 <= deadline)
        {
            if (!TryGetActiveProcessCount(_job, out uint active))
            {
                return false;
            }
            if (active == 0)
            {
                return true;
            }
            Thread.Sleep(25);
        }
        return false;
    }

    /// <summary>Stops closing the accepted READY job from terminating its process tree.</summary>
    internal bool TryReleaseAcceptedTree()
    {
        var limits = new JobExtendedLimitInformation();
        return SetInformationJobObject(
            _job.DangerousGetHandle(),
            JobObjectExtendedLimitInformation,
            in limits,
            Marshal.SizeOf<JobExtendedLimitInformation>());
    }

    public void Dispose()
    {
        _stream.Dispose();
        _job.Dispose();
    }

    private static ManagedProcessLifetimeStatus GetLeaseStatus(string statePath, string suffix)
    {
        if (!RepositoryPathSafety.TryNormalizeExactAbsolutePath(statePath, out string normalizedStatePath))
        {
            return ManagedProcessLifetimeStatus.Unavailable;
        }
        WindowsStableCustodyResult observation = WindowsStablePathCustody.TryAcquireFile(
            normalizedStatePath + suffix);
        using WindowsStablePathCustody? custody = observation.Custody;
        return observation.IsExactChildMissing ||
            (observation.IsAcquired && custody!.RevalidateClosedTree())
            ? ManagedProcessLifetimeStatus.Exited
            : observation.Issue == WindowsStableCustodyIssue.Contended
                ? ManagedProcessLifetimeStatus.Active
                : ManagedProcessLifetimeStatus.Unavailable;
    }

    private static ManagedProcessLifetimeStatus GetTreeStatus(string jobName)
    {
        using SafeFileHandle? job = OpenJob(jobName, JobObjectQuery);
        return job is null
            ? Marshal.GetLastPInvokeError() == ErrorFileNotFound
                ? ManagedProcessLifetimeStatus.Exited
                : ManagedProcessLifetimeStatus.Unavailable
            : TryGetActiveProcessCount(job, out uint active)
                ? active == 0
                    ? ManagedProcessLifetimeStatus.Exited
                    : ManagedProcessLifetimeStatus.Active
                : ManagedProcessLifetimeStatus.Unavailable;
    }

    private static bool TryGetActiveProcessCount(SafeFileHandle job, out uint active)
    {
        bool success = QueryInformationJobObject(
            job.DangerousGetHandle(),
            JobObjectBasicAccountingInformation,
            out JobBasicAccountingInformation information,
            Marshal.SizeOf<JobBasicAccountingInformation>(),
            out _);
        active = success ? information.ActiveProcesses : 0;
        return success;
    }

    private static SafeFileHandle? OpenOrCreateJob(string jobName)
    {
        IntPtr raw = CreateJobObject(IntPtr.Zero, jobName);
        if (raw is 0 or -1)
        {
            return null;
        }
#pragma warning disable CA2000 // Ownership transfers to the caller or the explicit failure path.
        var job = new SafeFileHandle(raw, ownsHandle: true);
#pragma warning restore CA2000
        var limits = new JobExtendedLimitInformation
        {
            BasicLimitInformation = new JobBasicLimitInformation
            {
                LimitFlags = JobObjectLimitKillOnJobClose,
            },
        };
        if (SetInformationJobObject(
                job.DangerousGetHandle(),
                JobObjectExtendedLimitInformation,
                in limits,
                Marshal.SizeOf<JobExtendedLimitInformation>()))
        {
            return job;
        }
        job.Dispose();
        return null;
    }

    private static SafeFileHandle? OpenJob(string jobName, uint access)
    {
        IntPtr raw = OpenJobObject(access, inheritHandle: false, jobName);
        return raw is 0 or -1 ? null : new SafeFileHandle(raw, ownsHandle: true);
    }

    private static string GetJobName(string statePath, string suffix)
    {
        string identity = FileSystemVersionManagerWriteLease.GetLockPath(statePath) + suffix;
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        return $"{JobNamePrefix}.{hash[..32]}";
    }

    private static string GetBootstrapInvocationJobName(string statePath, string suffix)
    {
        return $"{GetJobName(statePath, suffix)}.Invocation.{Guid.NewGuid():N}";
    }

    private static ManagedProcessLifetimeKind GetKind(string suffix)
    {
        return suffix switch
        {
            BootstrapSuffix => ManagedProcessLifetimeKind.Bootstrap,
            ApplicationSuffix => ManagedProcessLifetimeKind.Application,
            LauncherSuffix => ManagedProcessLifetimeKind.Launcher,
            _ => throw new ArgumentOutOfRangeException(nameof(suffix)),
        };
    }

    private static string GetSuffix(ManagedProcessLifetimeKind kind)
    {
        return kind switch
        {
            ManagedProcessLifetimeKind.Bootstrap => BootstrapSuffix,
            ManagedProcessLifetimeKind.Application => ApplicationSuffix,
            ManagedProcessLifetimeKind.Launcher => LauncherSuffix,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    private const int ErrorFileNotFound = 2;
    private const int JobObjectBasicAccountingInformation = 1;
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JobObjectLimitKillOnJobClose = 0x00002000;
    private const uint JobObjectQuery = 0x0004;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobBasicAccountingInformation
    {
        internal long TotalUserTime;
        internal long TotalKernelTime;
        internal long ThisPeriodTotalUserTime;
        internal long ThisPeriodTotalKernelTime;
        internal uint TotalPageFaultCount;
        internal uint TotalProcesses;
        internal uint ActiveProcesses;
        internal uint TotalTerminatedProcesses;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobBasicLimitInformation
    {
        internal long PerProcessUserTimeLimit;
        internal long PerJobUserTimeLimit;
        internal uint LimitFlags;
        internal UIntPtr MinimumWorkingSetSize;
        internal UIntPtr MaximumWorkingSetSize;
        internal uint ActiveProcessLimit;
        internal UIntPtr Affinity;
        internal uint PriorityClass;
        internal uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        internal ulong ReadOperationCount;
        internal ulong WriteOperationCount;
        internal ulong OtherOperationCount;
        internal ulong ReadTransferCount;
        internal ulong WriteTransferCount;
        internal ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobExtendedLimitInformation
    {
        internal JobBasicLimitInformation BasicLimitInformation;
        internal IoCounters IoInfo;
        internal UIntPtr ProcessMemoryLimit;
        internal UIntPtr JobMemoryLimit;
        internal UIntPtr PeakProcessMemoryUsed;
        internal UIntPtr PeakJobMemoryUsed;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "SetHandleInformation", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetHandleInformation(IntPtr handle, uint mask, uint flags);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateJobObject(IntPtr securityAttributes, string name);

    [LibraryImport("kernel32.dll", EntryPoint = "OpenJobObjectW", SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr OpenJobObject(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        string name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(
        IntPtr job,
        int informationClass,
        out JobBasicAccountingInformation information,
        int informationLength,
        out int returnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(
        IntPtr job,
        int informationClass,
        in JobExtendedLimitInformation information,
        int informationLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateJobObject(IntPtr job, uint exitCode);
}

internal enum ManagedProcessLifetimeLeaseAcquisitionOutcome
{
    Acquired,
    Busy,
    Unavailable,
}

/// <summary>Consumes the inherited lifetime under NFC's exact process protocol.</summary>
public static class InheritedManagedProcessLifetime
{
    internal static Nvt.Core.Launcher.Contracts.LauncherProtocolNames ProtocolNames { get; } = new(
        AnonymousPipeManagedApplicationProcess.ReadyPipeHandleEnvironment,
        AnonymousPipeManagedApplicationProcess.ExpectedVersionEnvironment,
        AnonymousPipeManagedLauncherProcess.ReadyPipeHandleEnvironment,
        AnonymousPipeManagedLauncherProcess.ExpectedReadyEnvironment,
        AnonymousPipeManagedLauncherProcess.BootstrapAdmissionPipeHandleEnvironment,
        BootstrapStartGate.ContextEnvironment,
        BootstrapStartGate.HandleEnvironment,
        ManagedProcessLifetimeLease.ContextEnvironment,
        ManagedProcessLifetimeLease.HandleEnvironment,
        ManagedProcessLifetimeLease.JobEnvironment,
        ManagedProcessLifetimeLease.StatePathEnvironment,
        ManagedProcessLifetimeLease.KindEnvironment,
        InheritedManagedBootstrapIdentityContext.EnvironmentName);

    private static readonly Nvt.Core.Launcher.Transport.InheritedManagedProcessLifetime Lifetime =
        new(ProtocolNames, ManagedProcessLifetimeLease.JobNamePrefix);

    /// <summary>Reports whether any lifetime field advertises a managed parent context.</summary>
    public static bool IsContextAdvertised()
    {
        return Lifetime.IsContextAdvertised();
    }

    /// <summary>Reports whether the Desktop READY channel advertises managed startup.</summary>
    public static bool IsApplicationReadyContextAdvertised()
    {
        return Lifetime.IsApplicationReadyContextAdvertised();
    }

    /// <summary>Captures and classifies the inherited lifetime context.</summary>
    public static IInheritedManagedProcessLifetimeCapture Capture(
        string? statePath,
        ManagedProcessLifetimeKind kind,
        bool managedContextAdvertised)
    {
        return new CaptureResult(Lifetime.Capture(
            statePath, (Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind)kind, managedContextAdvertised));
    }

    private sealed class CaptureResult(
        Nvt.Core.Launcher.Transport.IInheritedManagedProcessLifetimeCapture capture) : IInheritedManagedProcessLifetimeCapture
    {
        public InheritedManagedProcessLifetimeOutcome Outcome => (InheritedManagedProcessLifetimeOutcome)capture.Outcome;

        public void Dispose()
        {
            capture.Dispose();
        }
    }
}
