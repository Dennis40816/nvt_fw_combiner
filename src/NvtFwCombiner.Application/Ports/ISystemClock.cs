namespace NvtFwCombiner.Application.Ports;

/// <summary>Provides deterministic time to application use cases.</summary>
public interface ISystemClock
{
    /// <summary>Returns the current UTC timestamp.</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>Converts an already captured instant to the runtime computer's local calendar without reading time again.</summary>
    DateTimeOffset ToLocalTime(DateTimeOffset instant);
}
