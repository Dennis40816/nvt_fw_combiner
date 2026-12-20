using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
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

/// <summary>Creates deterministic byte sequences for artifact tests.</summary>
public static class TestByteSequence
{
    /// <summary>Creates bytes cycling through values from zero to 250.</summary>
    public static byte[] Sequence(int length)
    {
        byte[] bytes = new byte[length];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] = checked((byte)(index % 251));
        }

        return bytes;
    }
}

/// <summary>Rejects readiness refreshes in tests that do not use them.</summary>
public sealed class UnsupportedReadinessProvider : IRuntimeDependencyReadinessProvider
{
    /// <summary>Gets the shared readiness provider.</summary>
    public static UnsupportedReadinessProvider Instance { get; } = new();

    /// <summary>Rejects an unsupported readiness refresh.</summary>
    public ValueTask<RuntimeDependencyReadinessSnapshot> RefreshAsync(
        RuntimeDependencyReadinessRequest request,
        long generation,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }
}
