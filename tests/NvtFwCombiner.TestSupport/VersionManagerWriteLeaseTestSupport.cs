using Nvt.Core.Launcher.Persistence;

namespace NvtFwCombiner.TestSupport;

/// <summary>Creates explicit same-process lease outcomes for Application unit-test adapters.</summary>
public static class VersionManagerWriteLeaseTestSupport
{
    /// <summary>Returns one disposable uncontended writer lease.</summary>
    public static VersionManagerWriteLeaseResult Acquired()
    {
#pragma warning disable CA2000 // Ownership transfers to VersionManagerWriteLeaseResult.
        return new(VersionManagerWriteLeaseIssue.None, new LeaseHandle());
#pragma warning restore CA2000
    }

    /// <summary>Returns one typed writer-contention result without an owned handle.</summary>
    public static VersionManagerWriteLeaseResult Busy()
    {
        return new(VersionManagerWriteLeaseIssue.Busy);
    }

    private sealed class LeaseHandle : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
