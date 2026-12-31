// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.Reflection;
using Nvt.Core.Processes;

namespace NvtFwCombiner.Infrastructure.Tests.ExternalTools;

/// <summary>Drives the pinned Core runner's internal fault injection points from the original NFC tests.</summary>
internal sealed class CoreProcessHooks
{
    private const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly Type Runner = typeof(SystemExternalProcessRunner);
    private static readonly Type Reader = CoreType("BoundedProcessOutputReader");

    internal static readonly Func<ExternalProcessStartInfo, ProcessStartInfo> CreateProcessStartInfo =
        Runner.GetMethod("CreateProcessStartInfo", Static)!.CreateDelegate<Func<ExternalProcessStartInfo, ProcessStartInfo>>();

    internal delegate Process? StartWithFault(
        ProcessStartInfo startInfo, IReadOnlyList<ProcessInheritedHandle> handles,
        Func<bool> validate, Action? beforeFinalValidationForTesting = null, Action? afterCreateProcessForTesting = null);

    internal static readonly StartWithFault StartContained =
        CoreType("WindowsContainedProcessStarter").GetMethod("Start", Static)!.CreateDelegate<StartWithFault>();

    internal Action<Process>? TerminateTree { get; init; }
    internal Func<Func<bool>, Task<bool>>? ScheduleTermination { get; init; }
    internal Action<string>? Observe { get; init; }
    internal Func<Process, CancellationToken, Task>? ObserveExit { get; init; }
    internal Func<TextReader, CancellationToken, Task<object>>? Drain { get; init; }
    internal Action<IDisposable>? DisposeResource { get; init; }
    internal CapacityProbe? Capacity { get; init; }
    internal TimingProbe? Timing { get; init; }

    // Output tests need the real kill to finish even when scheduling it would outlast the confirmation window.
    internal static Task<bool> RunTerminationInline(Func<bool> work)
    {
        return Task.FromResult(work());
    }

    // Descendants inherit the working directory and can outlive the disposable script workspace.
    internal static ExternalProcessStartInfo CmdScript(string script, TimeSpan timeout)
    {
        return new ExternalProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Path.GetTempPath(),
            ["/d", "/q", "/c", script],
            timeout);
    }

    internal static ExternalProcessStartInfo PowerShellScript(string script, TimeSpan timeout)
    {
        return new ExternalProcessStartInfo(
            PowerShellPath(),
            Path.GetTempPath(),
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script],
            timeout);
    }

    internal static string PowerShellPath()
    {
        return Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    private static Type CoreType(string name)
    {
        return Runner.Assembly.GetType("Nvt.Core.Processes." + name, throwOnError: true)!;
    }

    internal SystemExternalProcessRunner Create()
    {
        Type type = CoreType("ExternalProcessRunnerSeams");
        object defaults = type.GetProperty("Production", Static)!.GetValue(null)!;
        object copy = type.GetMethod("<Clone>$")!.Invoke(defaults, null)!;
        void Set(string name, object? value)
        {
            if (value is not null)
            {
                type.GetProperty(name)!.SetValue(copy, value);
            }
        }

        Set(nameof(TerminateTree), TerminateTree);
        Set(nameof(ScheduleTermination), ScheduleTermination);
        Set(nameof(ObserveExit), ObserveExit);
        Set(nameof(DisposeResource), DisposeResource);
        Set(nameof(Capacity), Capacity?.Value);
        Set(nameof(Timing), Timing?.Value);
        if (Observe is not null)
        {
            Set(nameof(Observe), Bind(nameof(Report), "ExternalProcessRunnerPhase"));
        }
        if (Drain is not null)
        {
            Set(nameof(Drain), Bind(nameof(ReadAsync), "BoundedProcessOutput"));
        }
        return (SystemExternalProcessRunner)Runner.GetConstructor(Instance, null, [type], null)!.Invoke([copy]);
    }

    private Delegate Bind(string method, string argument)
    {
        MethodInfo factory = typeof(CoreProcessHooks).GetMethod(method, Instance)!.MakeGenericMethod(CoreType(argument));
        return (Delegate)factory.Invoke(this, null)!;
    }

    private Action<T> Report<T>() where T : struct
    {
        return phase => Observe!(phase.ToString()!);
    }

    private Func<TextReader, CancellationToken, Task<T>> ReadAsync<T>()
    {
        return async (reader, stop) => (T)await Drain!(reader, stop);
    }

    internal static Task<object> DrainPipe(TextReader reader, CancellationToken stop)
    {
        Task task = (Task)Reader.GetMethod("DrainProcessStreamAsync", Static)!.Invoke(null, [reader, stop])!;
        return ResultAsync(task);
    }

    private static async Task<object> ResultAsync(Task task)
    {
        await task;
        return task.GetType().GetProperty("Result")!.GetValue(task)!;
    }

    internal static (string Text, bool ReachedEndOfStream) Output(object result)
    {
        Type type = result.GetType();
        return ((string)type.GetProperty("Text")!.GetValue(result)!, (bool)type.GetProperty("ReachedEndOfStream")!.GetValue(result)!);
    }

    internal static async Task<(string Text, bool ReachedEndOfStream)> DrainAsync(TextReader reader, CancellationToken stop)
    {
        MethodInfo method = Reader.GetMethod("DrainAsync", Static, [typeof(TextReader), typeof(CancellationToken)])!;
        return Output(await ResultAsync((Task)method.Invoke(null, [reader, stop])!));
    }

    internal static readonly Func<TextReader, Task<string>> Read =
        Reader.GetMethod("ReadAsync", Static)!.CreateDelegate<Func<TextReader, Task<string>>>();

    internal static int MaximumCapturedCharacters => (int)Reader.GetField("MaximumCapturedCharacters", Static)!.GetRawConstantValue()!;
    internal static string TruncationMarker => (string)Reader.GetField("TruncationMarker", Static)!.GetRawConstantValue()!;

    internal sealed class CapacityProbe(int limit)
    {
        private static readonly Type Type = CoreType("ExternalProcessCapacity");
        internal object Value { get; } = Activator.CreateInstance(Type, limit)!;
        internal int InUse => (int)Type.GetProperty("InUse", Instance)!.GetValue(Value)!;

        internal bool TryReserve(out int count)
        {
            object?[] arguments = [null];
            bool reserved = (bool)Type.GetMethod("TryReserve", Instance)!.Invoke(Value, arguments)!;
            count = (int)arguments[0]!;
            return reserved;
        }

        internal void Release()
        {
            _ = Type.GetMethod("Release", Instance)!.Invoke(Value, null);
        }
    }

    internal sealed class TimingProbe
    {
        private static readonly Type Type = CoreType("ExternalProcessCleanupTiming");
        internal static TimingProbe Default { get; } = new(Type.GetProperty("Default", Static)!.GetValue(null)!);
        internal object Value { get; }
        internal TimeSpan Deadline => (TimeSpan)Type.GetProperty("Deadline")!.GetValue(Value)!;

        private TimingProbe(object value)
        {
            Value = value;
        }

        internal TimingProbe(TimeSpan deadline, TimeSpan grace, TimeSpan reserve)
            : this(Activator.CreateInstance(Type, deadline, grace, reserve)!)
        {
        }

        internal static long Ticks(TimeSpan duration)
        {
            return (long)Type.GetMethod("Ticks", Static, [typeof(TimeSpan)])!.Invoke(null, [duration])!;
        }

        internal (long HeldOutputGraceAt, long ReaderStopAt, long DeadlineAt) Schedule(long start)
        {
            object schedule = Type.GetMethod("Schedule", Instance, [typeof(long)])!.Invoke(Value, [start])!;
            long ReadPoint(string name)
            {
                return (long)schedule.GetType().GetProperty(name)!.GetValue(schedule)!;
            }
            return (ReadPoint("HeldOutputGraceAt"), ReadPoint("ReaderStopAt"), ReadPoint("DeadlineAt"));
        }
    }
}
