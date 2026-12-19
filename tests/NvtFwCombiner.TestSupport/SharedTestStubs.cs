using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.TestSupport;

/// <summary>Supplies fixed runtime facts for diagnostics tests.</summary>
public sealed class StubRuntimeProbe : ISystemRuntimeProbe
{
    /// <summary>Returns fixed runtime facts.</summary>
    public SystemRuntimeFacts Probe()
    {
        return new SystemRuntimeFacts(".NET test", "Windows test", "x64");
    }
}

/// <summary>Supplies the Unix epoch and UTC conversion for diagnostics tests.</summary>
public sealed class StubClock : ISystemClock
{
    /// <summary>Gets the fixed UTC timestamp.</summary>
    public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch;

    /// <summary>Converts the supplied timestamp to UTC.</summary>
    public DateTimeOffset ToLocalTime(DateTimeOffset instant)
    {
        return instant.ToUniversalTime();
    }
}

/// <summary>Forwards progress values synchronously to the supplied callback.</summary>
public sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
{
    /// <summary>Reports the value synchronously.</summary>
    public void Report(T value)
    {
        report(value);
    }
}
