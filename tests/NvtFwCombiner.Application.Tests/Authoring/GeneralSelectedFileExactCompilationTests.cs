using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies General terminal health remains exact-compilation-bound.</summary>
public sealed class GeneralSelectedFileExactCompilationTests
{
    /// <summary>Typed failures publish Error only against the current exact compilation.</summary>
    [Fact]
    public void ExactInspectionFailurePublishesTypedError()
    {
        (AuthoringSessionState session, AuthoringCapabilityCatalogSnapshot catalog) = CreateExactSession();
        AuthoringCapabilityRoute route = Assert.Single(catalog.Routes);
        AuthoringSlotInspectionStartResult started = session.BeginSlotFileInspection(
            "mapping-1",
            @"C:\firmware\source.bin");

        AuthoringSessionTransitionResult rejected = session.TryRejectSlotFileInspection(
            started.Lease!,
            new GeneralSelectedFileInspectionIssue(
                GeneralSelectedFileInspectionIssueCodes.InspectionFailed,
                "Unreadable.",
                "mapping-1"));

        Assert.True(rejected.Succeeded);
        AuthoringSlotState slot = Assert.Single(rejected.Snapshot!.Slots);
        Assert.Equal(AuthoringSlotLifecycle.Error, slot.Lifecycle);
        Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, slot.BlockingIssue!.IssueId);
        Assert.Equal(route.CompilationFingerprint, Assert.Single(rejected.Snapshot.DerivedPublications).CompilationFingerprint);
    }

    /// <summary>An accepted hash cannot cross the exact candidate length compiled before Checking.</summary>
    [Fact]
    public void ExactInspectionRejectsObservedLengthChange()
    {
        (AuthoringSessionState session, AuthoringCapabilityCatalogSnapshot catalog) = CreateExactSession();
        var draft = new GeneralMergeDraftState(
            new GeneralMergeOutputInitializer(8),
            new GeneralMappingDraftState(
            [
                new GeneralMappingDraftRow(
                    "mapping-1", ExplicitMappingOperationKind.CopyRange,
                    GeneralMappingSource.File(@"C:\firmware\source.bin"), new ByteRange(0, 4),
                    CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 4), OverlapPolicy.Reject, 1,
                    "Synthetic exact mapping."),
            ]));
        Assert.True(session.BeginSlotFileInspection("mapping-1", @"C:\firmware\source.bin").Succeeded);
        GeneralMergePreparationClaim claim = session.BeginGeneralMergePreparation();

        AuthoringSessionTransitionResult result = Accept(FileStamp.FromBytes([1, 2]));

        Assert.False(result.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, result.Issue!.Code);
        Assert.Equal(AuthoringSlotLifecycle.Checking, Assert.Single(session.CurrentSnapshot!.Slots).Lifecycle);
        // Only the length differs from an accepted inspection.
        Assert.True(Accept(FileStamp.FromBytes([1, 2, 3, 4])).Succeeded);

        AuthoringSessionTransitionResult Accept(FileStamp stamp)
        {
            return session.TryAcceptGeneralMerge(
                claim, catalog, draft,
                new Dictionary<string, GeneralSelectedFileInspection>(StringComparer.Ordinal)
                {
                    ["mapping-1"] = new GeneralSelectedFileInspection(
                        "mapping-1", claim.Revision, @"C:\firmware\source.bin", stamp),
                });
        }
    }

    /// <summary>A second compiled instance with the same fingerprints cannot replace the retained one.</summary>
    [Fact]
    public void MatchingFingerprintsKeepTheRetainedCompilationInstance()
    {
        var session = new AuthoringSessionState(ExperienceIds.GeneralMerge);
        Assert.True(session.Activate(Catalog()).Succeeded);
        ActiveSessionSnapshot retained = session.CurrentSnapshot!;
        AuthoringCapabilityCatalogSnapshot second = Catalog();
        Assert.Equal(retained.CompilationFingerprint, Assert.Single(second.Routes).CompilationFingerprint);
        Assert.NotSame(retained.ExactCapability, Assert.Single(second.Routes).ExactCapability);

        AuthoringSessionTransitionResult activated = session.Activate(second);
        AuthoringSessionTransitionResult accepted = session.TryAcceptGeneralMerge(
            session.BeginGeneralMergePreparation(), second,
            new GeneralMergeDraftState(new GeneralMergeOutputInitializer(8), new GeneralMappingDraftState([])),
            new Dictionary<string, GeneralSelectedFileInspection>(StringComparer.Ordinal));

        Assert.Equal(AuthoringSessionIssueCodes.InvalidPublication, activated.Issue!.Code);
        Assert.Equal(AuthoringSessionIssueCodes.InvalidPublication, accepted.Issue!.Code);
        Assert.Same(retained, session.CurrentSnapshot);

        static AuthoringCapabilityCatalogSnapshot Catalog()
        {
            return AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
                AuthoringInputSlotInspectionTestSupport.CreateCapability(ExperienceIds.GeneralMerge));
        }
    }

    private static (AuthoringSessionState Session, AuthoringCapabilityCatalogSnapshot Catalog) CreateExactSession()
    {
        var session = new AuthoringSessionState(ExperienceIds.GeneralMerge);
        var route = new AuthoringCapabilityRoute(
            new CapabilityRouteIdentity("NT51926", ExperienceIds.GeneralMerge, "not-applicable", "generic"),
            new string('a', 64),
            executionAdmitted: false,
            [new AuthoringSlotDefinitionReference("mapping-1", expectedLength: 4)],
            new string('1', 64));
        var catalog = new AuthoringCapabilityCatalogSnapshot(
            session.WorkflowId,
            new ResolutionToken("general-token"),
            [route]);
        Assert.True(session.Activate(catalog).Succeeded);
        return (session, catalog);
    }
}
