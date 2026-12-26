using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

public sealed partial class AuthoringInputSlotInspectionTests
{
    /// <summary>A selected prerequisite without bytes has a cause distinct from selected-file read failures.</summary>
    [Fact]
    public void UnavailableCompilationPrerequisiteHasSpecificIssueCode()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        CompiledAuthoringWorkflowService service = new(
            new FixedCapabilityResolver(capability, SourceSlot));
        CompiledAuthoringSelectedInput[] selected =
            [new CompiledAuthoringSelectedInput(SourceSlot, "source.bin", Bytes: null)];

        CompiledAuthoringInspectionBatch batch = service.InspectBatch(
            "NT-HEADLESS", new AuthoringRevision(7), selected);
        AuthoringInputSlotStatus unreadable = AuthoringInputSlotInspectionService.Inspect(
            capability, new AuthoringRevision(7), ReadySelection(), SourceSpace,
            sourceBytes: null, selectedPathHint: "source.bin");

        CompositionIssue prerequisite = Assert.Single(batch.Issues);
        Assert.Equal(InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable, prerequisite.Code);
        Assert.Equal("The exact authoring compilation prerequisite is unreadable.", prerequisite.Message);
        Assert.Equal(SourceSlot, prerequisite.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, prerequisite.Severity);
        Assert.Null(Assert.Single(batch.Catalog.Routes).ExactCapability);
        Assert.Equal(InputArtifactInspectionIssueCodes.SourceUnreadable, unreadable.InspectionIssueCode);
        Assert.NotEqual(prerequisite.Code, unreadable.InspectionIssueCode);
        Assert.True(unreadable.BlocksBuild);
        Assert.Equal(CompiledInputArtifactInspectionNextAction.SelectReadableInput, unreadable.InspectionNextAction);
        AuthoringInputSlotStatus status = Assert.Single(batch.Statuses.Values);
        Assert.Equal(prerequisite.Code, status.SelectionReadiness.IssueCode);
        Assert.Equal("source.bin", status.SelectedPathHint);
        Assert.True(status.SelectionReadiness.IsSelected);
        Assert.Equal(ResolvedChildReadiness.Blocked, status.Readiness);
        Assert.False(status.CanSelect);
        Assert.Equal(new InputSelectionNextAction(InputSelectionNextActionKind.CorrectSelection, SourceSlot),
            status.ReadinessNextAction);
        Assert.Null(status.InspectionLifecycle);
    }

    /// <summary>Definition-level discovery also preserves the unavailable prerequisite cause without fabricating slot health.</summary>
    [Fact]
    public void DiscoveryPrerequisiteUnavailableRetainsSpecificIssueCode()
    {
        ResolvedCapabilityRoute route = CreateRoute(ExperienceIds.StandardMerge);
        ResolvedCapability capability = CreateCapability(
            ExperienceIds.StandardMerge, publicationToken: route.ResolutionToken.Value);
        CapturedStandardResolver resolver = new(route, capability);
        CompiledAuthoringWorkflowService service = new(resolver);
        CompiledAuthoringSelectedInput[] selected =
            [new CompiledAuthoringSelectedInput(SourceSlot, "source.bin", Bytes: null)];

        CompiledAuthoringInspectionBatch batch = service.InspectBatch(
            "NT-HEADLESS", new AuthoringRevision(7), selected);

        Assert.Equal(InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable,
            Assert.Single(batch.Issues).Code);
        Assert.Empty(batch.Statuses);
        Assert.Equal(0, resolver.CapturedCalls);
        Assert.Equal(0, resolver.LengthOnlyCalls);
    }

    /// <summary>Picker admission is separate from inspecting an already-selected ready artifact.</summary>
    [Fact]
    public void SelectedReadyArtifactCanBeInspectedWhenPickerTransitionIsDisabled()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        InputSelectionMemberReadiness selected = ReadySelection() with
        {
            CanSelect = false,
        };

        AuthoringInputSlotStatus result = AuthoringInputSlotInspectionService.Inspect(
            capability,
            new AuthoringRevision(11),
            selected,
            SourceSpace,
            new byte[4]);

        Assert.Equal(AuthoringSlotLifecycle.Verified, result.InspectionLifecycle);
        Assert.False(result.CanSelect);
    }

    /// <summary>One Application use case normalizes address-space aliases and owns exact immutable publication.</summary>
    [Fact]
    public void PrepareExactSessionPublishesOneCurrentImmutableBatch()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        var service = new CompiledAuthoringWorkflowService(
            new FixedCapabilityResolver(capability, prerequisiteSlotId: null));
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        byte[] sourceBytes = [.. Enumerable.Repeat((byte)0x5A, 4)];
        CompiledAuthoringInputBinding[] bindings =
        [
            .. capability.CompiledComposition.V2Details.InputContract.SpaceBindings
                .Select(static binding => new CompiledAuthoringInputBinding(
                    binding.SlotId,
                    binding.AddressSpaceId)),
        ];

        CompiledAuthoringSessionPreparation prepared = service.PrepareExactSession(
            "NT-HEADLESS",
            session,
            [
                .. bindings.Select(binding => new CompiledAuthoringSelectedInput(
                    binding.AddressSpaceId,
                    $"{binding.AddressSpaceId}.bin",
                    sourceBytes)),
            ]);

        Assert.True(
            prepared.Succeeded,
            $"session={prepared.SessionIssue?.Code}:{prepared.SessionIssue?.Message}; selection={string.Join(',', prepared.Selection.Issues.Select(static issue => issue.Code))}; inspection={string.Join(',', prepared.Inspection?.Issues.Select(static issue => issue.Code) ?? [])}; current={prepared.Snapshot?.HasCurrentInputInspection}");
        Assert.Null(prepared.SessionIssue);
        Assert.Empty(prepared.Issues);
        ActiveSessionSnapshot snapshot = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        Assert.True(snapshot.HasCurrentInputInspection);
        Assert.Same(capability, snapshot.ExactCapability);
        Assert.Equal(
            bindings.Select(static binding => binding.SlotId),
            snapshot.Slots.Select(static slot => slot.DefinitionId));
        _ = Assert.Single(snapshot.DerivedPublications);
        Assert.All(snapshot.InputSlotStatuses, static status => Assert.True(status.IsTerminal));
        MetadataInspectionSnapshot metadata = Assert.IsType<MetadataInspectionSnapshot>(
            snapshot.MetadataInspection);
        Assert.Equal(snapshot.AuthoringRevision.Value, metadata.AuthoringRevision);
        Assert.Equal(
            snapshot.InputSlotStatuses.Select(static status => status.AddressSpaceId)
                .Order(StringComparer.Ordinal),
            metadata.ArtifactIdentities.Select(static identity => identity.ArtifactId));
        var naming =
            AcceptedOutputNamingInspection.Accept(snapshot);
        Assert.Same(metadata, naming.Snapshot);
        Assert.Equal(snapshot.AuthoringRevision.Value, naming.AuthoringRevision);
        AuthoringPublicationLease validationLease = session.CapturePublicationLease(
            AuthoringDerivedResultKind.Validation);
        Assert.True(session.TryPublish(
            validationLease,
            new AuthoringDerivedPublication(
                AuthoringDerivedResultKind.Validation,
                "validation-result")).Succeeded);
        Assert.Same(metadata, session.CurrentSnapshot!.MetadataInspection);
        AuthoringSessionTransitionResult readinessRefresh = session.Activate(prepared.Selection);
        Assert.True(readinessRefresh.Succeeded);
        Assert.Same(metadata, readinessRefresh.Snapshot!.MetadataInspection);
        Assert.True(readinessRefresh.Snapshot.HasCurrentInputInspection);
        Assert.Same(
            metadata,
            AcceptedOutputNamingInspection.Accept(readinessRefresh.Snapshot).Snapshot);

        Array.Fill(sourceBytes, (byte)0x00);
        Assert.All(snapshot.InputSlotStatuses, static status =>
            Assert.DoesNotContain((byte)0x00, status.AcceptedBytes!.Value.ToArray()));
        Assert.All(metadata.ArtifactIdentities, static identity =>
            Assert.NotEqual(new string('0', 64), identity.Sha256));
    }

    /// <summary>Republishing validation keeps the input leases until completion supplies a stamp.</summary>
    [Fact]
    public void InspectionLeasesSurviveRepublishingOnlyInTheirOwnSession()
    {
        ResolvedCapability exact = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringCapabilityCatalogSnapshot catalog = AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(exact);
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        Assert.True(session.Activate(catalog).Succeeded);
        AuthoringSlotInspectionStartResult start = session.BeginSlotFileInspection(SourceSlot, "source.bin");
        ActiveSessionSnapshot checking = Assert.IsType<ActiveSessionSnapshot>(start.Snapshot);
        AuthoringSlotInspectionLease inspection = Assert.IsType<AuthoringSlotInspectionLease>(start.Lease);
        AuthoringPublicationLease validation = session.CapturePublicationLease(AuthoringDerivedResultKind.Validation);
        AuthoringPublicationLease preview = session.CapturePublicationLease(
            AuthoringDerivedResultKind.Preview, checking.CompilationFingerprint);
        Assert.True(session.TryPublish(validation, new(AuthoringDerivedResultKind.Validation, "ready")).Succeeded);
        ActiveSessionSnapshot refreshed = Assert.IsType<ActiveSessionSnapshot>(session.CurrentSnapshot);
        Assert.NotSame(checking, refreshed);
        Assert.Equal(checking.PublicationIdentity, refreshed.PublicationIdentity);
        Assert.True(session.IsPublicationCurrent(validation));
        Assert.True(session.IsPublicationCurrent(preview));

        byte[] bytes = [1, 2, 3, 4];
        Dictionary<string, AuthoringInputSlotStatus> statuses = new(StringComparer.Ordinal)
        {
            [SourceSlot] = AuthoringInputSlotInspectionService.Inspect(
                exact, checking.AuthoringRevision, ReadySelection(), SourceSpace, bytes, "source.bin"),
        };
        AuthoringSessionState fork = session.Fork();
        Assert.False(fork.IsPublicationCurrent(preview));
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection,
            fork.TryCompleteSlotFileInspectionBatch(catalog, [inspection], statuses).Issue?.Code);
        Assert.Same(refreshed, fork.CurrentSnapshot);
        AuthoringCapabilityCatalogSnapshot equivalent = AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
            CreateCapability(ExperienceIds.StandardMerge));
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection,
            session.TryCompleteSlotFileInspectionBatch(equivalent, [inspection], statuses).Issue?.Code);
        Assert.Same(refreshed, session.CurrentSnapshot);

        AuthoringSessionTransitionResult completed = session.TryCompleteSlotFileInspectionBatch(catalog, [inspection], statuses);
        Assert.True(completed.Succeeded, completed.Issue?.Message);
        ActiveSessionSnapshot accepted = completed.Snapshot!;
        Assert.Equal(checking.PublicationIdentity, accepted.PublicationIdentity);
        Assert.Equal(FileStamp.FromBytes(bytes), Assert.Single(accepted.Slots).FileStamp);
        Assert.Same(exact, accepted.CurrentInputCapability);
        Assert.False(session.IsPublicationCurrent(preview));
        Assert.False(session.IsPublicationCurrent(validation));
    }

    /// <summary>Discovery alone can report a blocked input but cannot publish a compiled inspection.</summary>
    [Fact]
    public void DiscoveryWithoutTransitionCannotAcceptAnExactResultForTheSameRoute()
    {
        ResolvedCapability exact = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringCapabilityCatalogSnapshot discovery = AuthoringCapabilityCatalogSnapshot.FromDiscovery(exact, [SourceSlot]);
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        Assert.True(session.Activate(discovery).Succeeded);
        AuthoringSlotInspectionStartResult start = session.BeginSlotFileInspection(SourceSlot, "source.bin");
        AuthoringSlotInspectionLease lease = Assert.IsType<AuthoringSlotInspectionLease>(start.Lease);
        Dictionary<string, AuthoringInputSlotStatus> statuses = new(StringComparer.Ordinal)
        {
            [SourceSlot] = AuthoringInputSlotInspectionService.Inspect(
                exact, lease.AuthoringRevision, ReadySelection(), SourceSpace, new byte[4], "source.bin"),
        };
        AuthoringSessionTransitionResult refused = session.TryCompleteSlotFileInspectionBatch(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(exact), [lease], statuses);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, refused.Issue?.Code);
        Assert.Same(start.Snapshot, session.CurrentSnapshot);

        statuses[SourceSlot] = AuthoringInputSlotInspectionService.BlockBeforeCompilation(
            exact, lease.AuthoringRevision, SourceSlot, SourceSpace, "unreadable", "Source unavailable.", null, "source.bin");
        Assert.Equal(AuthoringSessionIssueCodes.InvalidPublication,
            session.TryAdoptExactSlotFileInspectionBatch(discovery, [statuses[SourceSlot]]).Issue?.Code);
        AuthoringSessionTransitionResult blocked = session.TryCompleteSlotFileInspectionBatch(discovery, [lease], statuses);
        Assert.True(blocked.Succeeded, blocked.Issue?.Message);
        ActiveSessionSnapshot snapshot = blocked.Snapshot!;
        Assert.Equal(lease.AuthoringRevision, snapshot.AuthoringRevision);
        Assert.Equal(ResolvedChildReadiness.Blocked, Assert.Single(snapshot.InputSlotStatuses).Readiness);
        Assert.Null(snapshot.CompilationFingerprint);
        Assert.Null(snapshot.ExactCapability);
        Assert.Null(snapshot.CurrentInputCapability);
        Assert.Null(snapshot.MetadataInspection);
        Assert.Empty(snapshot.DerivedPublications);
    }

    /// <summary>Completed input adopts the retained equivalent plan or advances the selection for a new compilation.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(4, 3)]
    public void CompletedBatchBindsTheAcceptedPlanAndCannotReplaceALaterSelection(int targetStart, long revision)
    {
        ResolvedCapability original = CreateCapability(ExperienceIds.AbMerge);
        ResolvedCapability inspected = CreateCapability(ExperienceIds.AbMerge, targetStart);
        AuthoringSessionState session = new(ExperienceIds.AbMerge);
        Assert.True(session.Activate(AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(original)).Succeeded);
        AuthoringCapabilityCatalogSnapshot catalog = AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(inspected);
        byte[] bytes = [1, 2, 3, 4];
        AuthoringInputSlotStatus status = AuthoringInputSlotInspectionService.Inspect(
            inspected, session.CurrentAuthoringRevision, ReadySelection(), SourceSpace, bytes, "first.bin");

        AuthoringSessionTransitionResult result = session.TryAdoptExactSlotFileInspectionBatch(catalog, [status]);

        Assert.True(result.Succeeded, result.Issue?.Message);
        ActiveSessionSnapshot accepted = result.Snapshot!;
        Assert.Equal(new AuthoringRevision(revision), accepted.AuthoringRevision);
        Assert.Same(targetStart == 0 ? original : inspected, accepted.CurrentInputCapability);
        AuthoringInputSlotStatus adopted = Assert.Single(accepted.InputSlotStatuses);
        Assert.True(adopted.BelongsTo(accepted));
        Assert.Same(status.AcceptedByteArray, adopted.AcceptedByteArray);
        Assert.Same(status.Inspection, adopted.Inspection);
        Assert.Equal(FileStamp.FromBytes(bytes), Assert.Single(accepted.Slots).FileStamp);
        Assert.Equal(revision, accepted.MetadataInspection!.AuthoringRevision);
        Assert.Equal(AuthoringDerivedResultKind.Inspection, Assert.Single(accepted.DerivedPublications).Kind);

        AuthoringInputSlotStatus late = AuthoringInputSlotInspectionService.Inspect(
            inspected, accepted.AuthoringRevision, ReadySelection(), SourceSpace, bytes, "first.bin");
        AuthoringSlotInspectionStartResult latest = session.BeginSlotFileInspection(SourceSlot, "latest.bin");
        Assert.True(latest.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection,
            session.TryAdoptExactSlotFileInspectionBatch(catalog, [late]).Issue?.Code);
        Assert.Same(latest.Snapshot, session.CurrentSnapshot);
        Assert.Equal("latest.bin", Assert.Single(session.CurrentSnapshot!.Slots).SelectedPath);
    }

    /// <summary>One finished CtrlRAM slot cannot replace the session while the reference is missing.</summary>
    [Fact]
    public void IncompleteCompletedBatchLeavesTheSelectionAndLeaseIntact()
    {
        ResolvedCapability exact = CreateCapability(ExperienceIds.CtrlRamReplace);
        AuthoringCapabilityCatalogSnapshot catalog = AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(exact);
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        Assert.True(session.Activate(catalog).Succeeded);
        ActiveSessionSnapshot? before = session.CurrentSnapshot;
        AuthoringPublicationLease lease = session.CapturePublicationLease(AuthoringDerivedResultKind.Validation);
        AuthoringInputSlotStatus status = AuthoringInputSlotInspectionService.Inspect(
            exact, lease.AuthoringRevision, ReadySelection(), SourceSpace, new byte[4], "source.bin");

        AuthoringSessionTransitionResult result = session.TryAdoptExactSlotFileInspectionBatch(catalog, [status]);

        Assert.Equal(AuthoringSessionIssueCodes.InvalidPublication, result.Issue?.Code);
        Assert.Same(before, session.CurrentSnapshot);
        Assert.True(session.IsPublicationCurrent(lease));
    }

    /// <summary>A retained exact batch never rediscovers or recompiles its workflow.</summary>
    [Fact]
    public void RetainedExactInspectionSkipsResolverCompilation()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        var resolver = new CountingRejectingResolver(ExperienceIds.StandardMerge);
        var service = new CompiledAuthoringWorkflowService(resolver);
        CompiledInputSlotRequirement slot = Assert.Single(
            capability.CompiledComposition.V2Details.InputContract.Slots);

        CompiledAuthoringInspectionBatch result = service.InspectBatch(
            "NT-HEADLESS",
            new AuthoringRevision(6),
            [new CompiledAuthoringSelectedInput(slot.SlotId, "source.bin", new byte[4])],
            capability);

        Assert.Empty(result.Issues);
        Assert.Same(capability, Assert.Single(result.Catalog.Routes).ExactCapability);
        Assert.Equal(0, resolver.DiscoverCalls);
        Assert.Equal(0, resolver.ResolveCalls);
        Assert.All(result.Statuses.Values, static status => Assert.True(status.IsTerminal));
    }

    /// <summary>File identity alone cannot compile an exact route; captured bytes still distinguish equal lengths.</summary>
    [Fact]
    public void DefinitionDiscoveryKeepsFileStampUncompiledAndCompilesEachCapturedContent()
    {
        ResolvedCapabilityRoute route = CreateRoute(ExperienceIds.StandardMerge);
        ResolvedCapability capability = CreateCapability(
            ExperienceIds.StandardMerge,
            publicationToken: route.ResolutionToken.Value);
        var resolver = new CapturedStandardResolver(route, capability);
        var service = new CompiledAuthoringWorkflowService(resolver);
        var revision = new AuthoringRevision(1);
        byte[] first = [1, 2, 3, 4];
        byte[] second = [4, 3, 2, 1];

        CompiledAuthoringSelectionSnapshot picker = service.ProjectSelection(
            "NT-HEADLESS", revision, [SourceSlot],
            new Dictionary<string, FileStamp>(StringComparer.Ordinal)
            {
                [SourceSlot] = FileStamp.FromBytes(first),
            });
        Assert.Null(Assert.Single(picker.Catalog.Routes).ExactCapability);
        Assert.Null(Assert.Single(picker.Catalog.Routes).CompilationFingerprint);
        Assert.Equal(ResolvedChildReadiness.Ready, Assert.Single(picker.Slots).Readiness);
        Assert.True(Assert.Single(picker.Slots).CanSelect);
        Assert.Null(Assert.Single(picker.Slots).NextAction);
        Assert.Equal(0, resolver.CapturedCalls);
        Assert.Equal(0, resolver.LengthOnlyCalls);

        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation acceptedFirst = service.PrepareExactSession(
            "NT-HEADLESS", session,
            [new CompiledAuthoringSelectedInput(SourceSlot, "source.bin", first)]);
        Assert.True(acceptedFirst.Succeeded,
            string.Join(" | ", acceptedFirst.Issues.Select(static issue => issue.Code)));
        first[0] = 0xFF;
        CompiledAuthoringSessionPreparation acceptedSecond = service.PrepareExactSession(
            "NT-HEADLESS", session,
            [new CompiledAuthoringSelectedInput(SourceSlot, "source.bin", second)]);

        Assert.True(acceptedSecond.Succeeded,
            string.Join(" | ", acceptedSecond.Issues.Select(static issue => issue.Code)));
        Assert.Equal(2, resolver.CapturedCalls);
        Assert.Equal(0, resolver.LengthOnlyCalls);
        Assert.Equal([1, 2, 3, 4], resolver.CapturedInputs[0]);
        Assert.Equal(second, resolver.CapturedInputs[1]);
        Assert.NotSame(acceptedFirst.Snapshot, acceptedSecond.Snapshot);
        Assert.Same(acceptedSecond.Snapshot, session.CurrentSnapshot);
        Assert.Equal([1, 2, 3, 4], acceptedFirst.Snapshot!.InputSlotStatuses.Single().AcceptedBytes!.Value.ToArray());
        Assert.Equal(second, acceptedSecond.Snapshot!.InputSlotStatuses.Single().AcceptedBytes!.Value.ToArray());
    }

    /// <summary>An exact result from another publication cannot satisfy the reviewed transition.</summary>
    [Fact]
    public void DefinitionDiscoveryRejectsDifferentPublicationAfterCapturedCompilation()
    {
        ResolvedCapabilityRoute route = CreateRoute(ExperienceIds.StandardMerge);
        ResolvedCapability stale = CreateCapability(ExperienceIds.StandardMerge);
        var service = new CompiledAuthoringWorkflowService(
            new CapturedStandardResolver(route, stale));

        CompiledAuthoringSelectionSnapshot result = service.ProjectCapturedSelection(
            "NT-HEADLESS", new AuthoringRevision(1), [SourceSlot], new byte[4]);

        Assert.Null(Assert.Single(result.Catalog.Routes).ExactCapability);
        Assert.Contains(result.Issues, static issue =>
            issue.Code == AuthoringSessionIssueCodes.StalePublication);
        Assert.Equal(ResolvedChildReadiness.Blocked, Assert.Single(result.Slots).Readiness);
        Assert.Equal(InputSelectionNextActionKind.CorrectSelection,
            Assert.Single(result.Slots).NextAction!.Kind);
    }

    private sealed class CapturedStandardResolver(
        ResolvedCapabilityRoute route,
        ResolvedCapability capability) : ICompiledAuthoringWorkflowResolver
    {
        public string WorkflowId => ExperienceIds.StandardMerge;
        public int CapturedCalls { get; private set; }
        public int LengthOnlyCalls { get; private set; }
        public List<byte[]> CapturedInputs { get; } = [];

        public CompiledAuthoringWorkflowDiscovery Discover(string icId)
        {
            var transition = new ReviewedDiscoveryTransition(
                route.ResolutionToken,
                route.Identity.WorkflowId,
                route.Identity.IcId,
                route.Identity.IcCountVariant,
                new ReviewedDiscoveryExactMember(
                    route.Identity.RouteId, route.CapabilityFingerprint),
                SourceSlot,
                [new ReviewedDiscoveryExactMember(
                    capability.Identity.RouteId, capability.CapabilityFingerprint)]);
            return new CompiledAuthoringWorkflowDiscovery(
                null, [SourceSlot], SourceSlot, transition,
                [new CompiledAuthoringInputBinding(SourceSlot, SourceSpace)], route);
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            CompilationPrerequisite prerequisite,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            if (prerequisite is not ContentPrerequisite { Content: { } capturedPrerequisite })
            {
                LengthOnlyCalls++;
                throw new InvalidOperationException("Definition discovery must not dispatch length-only compilation.");
            }

            CapturedCalls++;
            CapturedInputs.Add(capturedPrerequisite.ToArray());
            return new CompiledAuthoringWorkflowResolution(capability, []);
        }
    }

    /// <summary>Reprojecting the same exact capability is an identity-preserving no-op.</summary>
    [Fact]
    public void SessionRetainsTheSameExactCapabilityInstance()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        Assert.True(session.Activate(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(capability)).Succeeded);
        ActiveSessionSnapshot first = session.CurrentSnapshot!;

        AuthoringSessionTransitionResult repeated = session.Activate(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(capability));

        Assert.True(repeated.Succeeded);
        Assert.Same(first, repeated.Snapshot);
        Assert.Same(capability, repeated.Snapshot!.ExactCapability);
    }

    /// <summary>Equal fingerprint strings cannot substitute a different compiled object.</summary>
    [Fact]
    public void SessionRejectsDifferentCapabilityInstanceWithEqualFingerprints()
    {
        ResolvedCapability accepted = CreateCapability(ExperienceIds.StandardMerge);
        ResolvedCapability duplicate = CreateCapability(ExperienceIds.StandardMerge);
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        Assert.True(session.Activate(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(accepted)).Succeeded);

        AuthoringSessionTransitionResult replacement = session.Activate(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(duplicate));

        Assert.False(replacement.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.InvalidPublication, replacement.Issue!.Code);
        Assert.Same(accepted, session.CurrentSnapshot!.ExactCapability);
    }

    private sealed class CountingRejectingResolver(string workflowId)
        : ICompiledAuthoringWorkflowResolver
    {
        public string WorkflowId { get; } = workflowId;

        public int DiscoverCalls { get; private set; }

        public int ResolveCalls { get; private set; }

        public CompiledAuthoringWorkflowDiscovery Discover(string icId)
        {
            DiscoverCalls++;
            throw new InvalidOperationException("Retained exact inspection must not rediscover.");
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            CompilationPrerequisite prerequisite,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            ResolveCalls++;
            throw new InvalidOperationException("Retained exact inspection must not recompile.");
        }
    }

    private sealed class FixedCapabilityResolver(
        ResolvedCapability capability,
        string? prerequisiteSlotId) : ICompiledAuthoringWorkflowResolver
    {
        public string WorkflowId => capability.Identity.WorkflowId;

        public CompiledAuthoringWorkflowDiscovery Discover(string icId)
        {
            return new CompiledAuthoringWorkflowDiscovery(
                capability,
                [
                    .. capability.CompiledComposition.V2Details.InputContract.Slots
                        .Select(static slot => slot.SlotId),
                ],
                prerequisiteSlotId,
                prerequisiteSlotId is { } prerequisite
                    ? new ReviewedDiscoveryTransition(
                        capability.ResolutionToken,
                        capability.Identity.WorkflowId,
                        capability.Identity.IcId,
                        capability.Identity.IcCountVariant,
                        new ReviewedDiscoveryExactMember(
                            capability.Identity.RouteId, capability.CapabilityFingerprint),
                        prerequisite,
                        [new ReviewedDiscoveryExactMember(
                            capability.Identity.RouteId, capability.CapabilityFingerprint)])
                    : null);
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            CompilationPrerequisite prerequisite,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            return new CompiledAuthoringWorkflowResolution(capability, []);
        }
    }
}
