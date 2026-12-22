namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Releases a test store's writer ownership when disposed.</summary>
internal sealed class ReleaseWriter(Action release) : IDisposable
{
    /// <summary>Runs the writer release action.</summary>
    public void Dispose()
    {
        release();
    }
}
