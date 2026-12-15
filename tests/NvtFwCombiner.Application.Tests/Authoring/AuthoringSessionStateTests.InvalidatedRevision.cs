// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Tests isolated, host-independent authoring-session transitions.</summary>
public sealed partial class AuthoringSessionStateTests
{
    /// <summary>Revoking derived work retains identity but rejects leases even after reactivation.</summary>
    [Fact]
    public void DerivedInvalidationPreservesSelectionAndCannotReviveWork()
    {
        AuthoringSessionState session = new("customized-merge");
        session.InvalidateDerivedPublications();
        Assert.Null(session.CurrentSnapshot);
        AuthoringCapabilityCatalogSnapshot catalog = Catalog("customized-merge", "token",
            Route("NT51929", "customized-merge", "single", "map", "fingerprint", "source"));
        ActiveSessionSnapshot initial = Activate(session, catalog);
        AuthoringPublicationLease lease = session.CapturePublicationLease(AuthoringDerivedResultKind.Validation);
        AuthoringDerivedPublication publication = new(AuthoringDerivedResultKind.Validation, "accepted", null);
        Assert.True(session.TryPublish(lease, publication).Succeeded);

        session.InvalidateDerivedPublications();

        ActiveSessionSnapshot revoked = Assert.IsType<ActiveSessionSnapshot>(session.CurrentSnapshot);
        Assert.Equal(initial.SelectedRouteId, revoked.SelectedRouteId);
        Assert.Equal(initial.ResolutionToken, revoked.ResolutionToken);
        Assert.Equal(initial.CapabilityFingerprint, revoked.CapabilityFingerprint);
        Assert.Equal(initial.Slots, revoked.Slots);
        Assert.Equal(initial.DraftState, revoked.DraftState);
        Assert.True(revoked.AuthoringRevision.Value > initial.AuthoringRevision.Value);
        Assert.Empty(revoked.DerivedPublications);
        Assert.False(session.IsPublicationCurrent(lease));
        Assert.Equal(AuthoringSessionIssueCodes.StalePublication, session.TryPublish(lease, publication).Issue?.Code);
        Assert.Same(revoked, Activate(session, catalog));
        Assert.False(session.IsPublicationCurrent(lease));
        AuthoringPublicationLease current = session.CapturePublicationLease(AuthoringDerivedResultKind.Validation);
        Assert.True(session.TryPublish(current, publication).Succeeded);
    }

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
