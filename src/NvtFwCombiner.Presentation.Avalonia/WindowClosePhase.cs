namespace NvtFwCombiner.Presentation.Avalonia;

internal enum WindowClosePhase
{
    Open,
    Draining,
    Sealing,
    HandingOff,
    Recovering,
    Closing,
    Closed,
}
