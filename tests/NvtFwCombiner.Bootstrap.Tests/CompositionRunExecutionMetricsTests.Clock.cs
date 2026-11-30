using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Counts only actual instant reads; local conversion never consumes another instant.</summary>
public sealed partial class CompositionRunExecutionMetricsTests
{
    private sealed class CountingClock : ISystemClock
    {
        private int _callCount;

        internal int RunCount
        {
            get
            {
                Assert.Equal(0, _callCount % 2);
                return _callCount / 2;
            }
        }

        public DateTimeOffset UtcNow => StartedAtUtc.AddSeconds(_callCount++);

        public DateTimeOffset ToLocalTime(DateTimeOffset instant)
        {
            return instant.ToUniversalTime();
        }
    }
}
