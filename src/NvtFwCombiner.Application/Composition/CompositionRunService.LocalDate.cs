namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private (DateTimeOffset Utc, DateTimeOffset Local) CaptureRunTime()
    {
        DateTimeOffset instant = _clock.UtcNow;
        return (instant, _clock.ToLocalTime(instant));
    }
}
