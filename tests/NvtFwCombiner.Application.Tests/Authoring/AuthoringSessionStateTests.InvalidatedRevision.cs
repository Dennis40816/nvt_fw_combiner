// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Tests isolated, host-independent authoring-session transitions.</summary>
public sealed partial class AuthoringSessionStateTests
{
    /// <summary>Reactivation cannot revive a lease captured before one or more publication invalidations.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanonicalReactivationKeepsRevokedLeaseInvalid(bool invalidateAgain)
    {
        AuthoringSessionState session = new("ctrlram-replace");
        AuthoringCapabilityCatalogSnapshot catalog = Catalog("ctrlram-replace", "token",
            Route("NT51929", "ctrlram-replace", "single", "map", "fingerprint", "reference"));
        ActiveSessionSnapshot initial = Activate(session, catalog);
        AuthoringPublicationLease lease = session.CapturePublicationLease(AuthoringDerivedResultKind.Inspection);

        session.InvalidateCanonicalPublication();
        if (invalidateAgain) { session.InvalidateCanonicalPublication(); }

        Assert.Null(session.CurrentSnapshot);
        Assert.False(session.IsPublicationCurrent(lease));
        AuthoringRevision emptyRevision = session.CurrentAuthoringRevision;
        Assert.True(emptyRevision.Value > initial.AuthoringRevision.Value);
        ActiveSessionSnapshot reactivated = Activate(session, catalog);
        Assert.Equal(emptyRevision, reactivated.AuthoringRevision);
        Assert.False(session.IsPublicationCurrent(lease));
        Assert.True(session.IsPublicationCurrent(session.CapturePublicationLease(AuthoringDerivedResultKind.Inspection)));
    }
}
