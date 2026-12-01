using System.Diagnostics;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Captures opt-in process-local startup milestones without affecting normal launches.</summary>
internal sealed class StartupTraceSession
{
    internal const string OutputPathEnvironmentVariable = "NFC_STARTUP_TRACE_PATH";
    private readonly List<StartupTracePoint>? _points;
    private readonly Func<long> _allocatedBytesProvider;
    private readonly Func<long> _timestampProvider;
    private readonly Func<DateTimeOffset> _utcNowProvider;
    private readonly bool _isTimingEnabled;
    private readonly long _originAllocatedBytes;
    private readonly long _originTimestamp;
    private readonly DateTimeOffset _startedUtc;
    private readonly string? _outputPath;
    private bool _isComplete;
    private bool _profileAdmissionMarked;

    private StartupTraceSession(
        string? outputPath,
        Func<long> timestampProvider,
        Func<DateTimeOffset> utcNowProvider,
        Func<long> allocatedBytesProvider,
        long originTimestamp,
        long originAllocatedBytes,
        DateTimeOffset startedUtc,
        bool isTimingEnabled)
    {
        _outputPath = outputPath;
        _timestampProvider = timestampProvider;
        _utcNowProvider = utcNowProvider;
        _allocatedBytesProvider = allocatedBytesProvider;
        _originTimestamp = originTimestamp;
        _originAllocatedBytes = originAllocatedBytes;
        _startedUtc = startedUtc;
        _isTimingEnabled = isTimingEnabled;
        if (outputPath is not null)
        {
            _points = [new StartupTracePoint("managed-entry", 0, 0, 0)];
        }
    }

    internal static StartupTraceSession Disabled { get; } =
        new(null, Stopwatch.GetTimestamp, GetUtcNow, static () => 0, 0, 0, default, false);

    internal bool IsEnabled => _points is not null;

    internal TimeSpan? ElapsedSinceManagedEntry => _isTimingEnabled
        ? Stopwatch.GetElapsedTime(_originTimestamp, _timestampProvider())
        : null;

    internal static StartupTraceSession StartFromEnvironment()
    {
        return Create(
            Environment.GetEnvironmentVariable(OutputPathEnvironmentVariable),
            measureWithoutOutput: true);
    }

    internal static StartupTraceSession Create(
        string? outputPath,
        Func<long>? timestampProvider = null,
        Func<DateTimeOffset>? utcNowProvider = null,
        Func<long>? allocatedBytesProvider = null,
        bool measureWithoutOutput = false)
    {
        string? normalizedPath = string.IsNullOrWhiteSpace(outputPath) ? null : outputPath.Trim();
        if (normalizedPath is null && !measureWithoutOutput)
        {
            return Disabled;
        }

        Func<long> timestamps = timestampProvider ?? Stopwatch.GetTimestamp;
        Func<DateTimeOffset> utcNow = utcNowProvider ?? GetUtcNow;
        Func<long> allocatedBytes = allocatedBytesProvider ?? GetAllocatedBytes;
        return new StartupTraceSession(
            normalizedPath,
            timestamps,
            utcNow,
            allocatedBytes,
            timestamps(),
            allocatedBytes(),
            utcNow(),
            true);
    }

    internal void MarkProfileAdmission(BuiltInProfileAdmission? admission)
    {
        if (admission is null || _points is null || _isComplete || _profileAdmissionMarked)
        {
            return;
        }
        Mark(admission.Source switch
        {
            BuiltInProfileAdmissionSource.Prebuilt => "startup-warmup.catalog-admission.prebuilt",
            BuiltInProfileAdmissionSource.Json => "startup-warmup.catalog-admission.json",
            BuiltInProfileAdmissionSource.EmbeddedIc => "startup-warmup.catalog-admission.embedded-ic",
            _ => throw new ArgumentOutOfRangeException(nameof(admission)),
        });
        _profileAdmissionMarked = true;
    }

    internal void Mark(string stage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stage);
        if (_points is null || _isComplete)
        {
            return;
        }

        double elapsedMilliseconds = Stopwatch.GetElapsedTime(
            _originTimestamp,
            _timestampProvider()).TotalMilliseconds;
        long allocatedBytes = Math.Max(0, _allocatedBytesProvider() - _originAllocatedBytes);
        long previousAllocatedBytes = _points[^1].AllocatedBytesSinceManagedEntry;
        _points.Add(new StartupTracePoint(
            stage,
            elapsedMilliseconds,
            allocatedBytes,
            Math.Max(0, allocatedBytes - previousAllocatedBytes)));
    }

    internal bool Complete(
        string finalStage,
        IReadOnlyList<ShellPreloadStageSnapshot>? preloadStages = null)
    {
        if (_points is null || _outputPath is null || _isComplete)
        {
            return false;
        }

        Mark(finalStage);
        _isComplete = true;
        return StartupTraceFileSink.TryWrite(
            _outputPath,
            _startedUtc,
            _utcNowProvider(),
            _points,
            preloadStages ?? []);
    }

    private static DateTimeOffset GetUtcNow()
    {
        return DateTimeOffset.UtcNow;
    }

    private static long GetAllocatedBytes()
    {
        return GC.GetTotalAllocatedBytes(precise: false);
    }
}

internal sealed record StartupTracePoint(
    string Stage,
    double ElapsedMilliseconds,
    long AllocatedBytesSinceManagedEntry,
    long AllocationDeltaBytes);
