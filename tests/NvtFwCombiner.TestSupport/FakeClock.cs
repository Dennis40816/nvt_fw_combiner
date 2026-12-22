using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.TestSupport;

/// <summary>Deterministic clock that returns caller-provided UTC timestamps in sequence.</summary>
public sealed class FakeClock : ISystemClock
{
    private readonly Queue<DateTimeOffset> _timestamps;
    private readonly TimeZoneInfo _localTimeZone;

    /// <summary>Creates a clock over the supplied timestamp sequence.</summary>
    public FakeClock(IEnumerable<DateTimeOffset> timestamps, TimeZoneInfo? localTimeZone = null)
    {
        ArgumentNullException.ThrowIfNull(timestamps);

        _timestamps = new Queue<DateTimeOffset>(timestamps);
        _localTimeZone = localTimeZone ?? TimeZoneInfo.Utc;
    }

    /// <inheritdoc />
    public DateTimeOffset UtcNow => _timestamps.Dequeue();

    /// <inheritdoc />
    public DateTimeOffset ToLocalTime(DateTimeOffset instant)
    {
        return TimeZoneInfo.ConvertTime(instant, _localTimeZone);
    }
}
