using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.Composition;

internal static class CompositionRunTime
{
    internal static (DateTimeOffset Utc, DateTimeOffset Local) Capture(ISystemClock clock, DateTimeOffset? namingInstant = null)
    {
        DateTimeOffset instant = namingInstant ?? clock.UtcNow;
        return (instant, clock.ToLocalTime(instant));
    }
}
