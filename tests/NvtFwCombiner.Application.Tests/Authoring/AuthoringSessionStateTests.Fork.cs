// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Tests copies that try a change before the session publishes it.</summary>
public sealed partial class AuthoringSessionStateTests
{
    /// <summary>A change made on a copy stays off the session until the session adopts the copy.</summary>
    [Fact]
    public void ForkChangesReachTheSessionOnlyThroughAdoption()
    {
        AuthoringSessionState session = new("ctrlram-replace") { OutputFillByte = 0x5A };
        ActiveSessionSnapshot claimed = Activate(session, ForkCatalog());
        AuthoringPublicationLease lease = session.CapturePublicationLease(AuthoringDerivedResultKind.Inspection);

        AuthoringSessionState fork = session.Fork();
        Assert.Same(claimed, fork.CurrentSnapshot);
        Assert.Equal(session.OutputFillByte, fork.OutputFillByte);
        Assert.False(fork.IsPublicationCurrent(lease));
        ActiveSessionSnapshot changed = SetFile(fork, "reference", "reference.bin", Stamp(4, 1));

        Assert.Same(claimed, session.CurrentSnapshot);
        Assert.True(session.IsPublicationCurrent(lease));
        Assert.True(session.TryAdopt(claimed, fork));
        Assert.Same(changed, session.CurrentSnapshot);
        Assert.False(session.IsPublicationCurrent(lease));
    }

    /// <summary>A copy of a snapshot that the session has since replaced writes nothing.</summary>
    [Fact]
    public void StaleForkWritesNothing()
    {
        AuthoringSessionState session = new("ctrlram-replace");
        ActiveSessionSnapshot claimed = Activate(session, ForkCatalog());
        AuthoringSessionState fork = session.Fork();
        fork.InvalidateCanonicalPublication();
        ActiveSessionSnapshot newer = SetFile(session, "reference", "newer.bin", Stamp(5, 2));

        Assert.False(session.TryAdopt(claimed, fork));

        Assert.Same(newer, session.CurrentSnapshot);
        Assert.Same(newer, Select(session, "NT51929", "single"));
    }

    private static AuthoringCapabilityCatalogSnapshot ForkCatalog()
    {
        return Catalog("ctrlram-replace", "token",
            Route("NT51929", "ctrlram-replace", "single", "map", "fingerprint", "reference"));
    }
}
