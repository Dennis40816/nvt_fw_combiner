using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.Composition;

internal static class CompositionRunTime
{
    internal static (DateTimeOffset Utc, DateTimeOffset Local) Capture(ISystemClock clock)
    {
        DateTimeOffset instant = clock.UtcNow;
        return (instant, clock.ToLocalTime(instant));
    }
}
