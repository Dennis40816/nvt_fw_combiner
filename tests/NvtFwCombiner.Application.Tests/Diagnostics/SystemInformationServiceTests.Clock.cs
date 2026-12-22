using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.Tests.Diagnostics;

/// <summary>Supplies deterministic diagnostic instants without using the computer's local zone.</summary>
public sealed partial class SystemInformationServiceTests
{
    private sealed class StubClock : ISystemClock
    {
        private long _ticks;

        public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch.AddSeconds(_ticks++);

        public DateTimeOffset ToLocalTime(DateTimeOffset instant)
        {
            return instant.ToUniversalTime();
        }
    }
}
