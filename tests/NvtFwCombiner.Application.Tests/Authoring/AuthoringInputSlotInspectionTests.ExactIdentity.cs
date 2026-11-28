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
        Assert.Equal(ResolvedChildReadiness.Blocked, status.Readiness);
        Assert.False(status.CanSelect);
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
            long? prerequisiteLength,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            LengthOnlyCalls++;
            throw new InvalidOperationException("Definition discovery must not dispatch length-only compilation.");
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            ReadOnlyMemory<byte> capturedPrerequisite,
            IReadOnlyCollection<string> selectedSlotIds)
        {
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
            long? prerequisiteLength,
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
            long? prerequisiteLength,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            return new CompiledAuthoringWorkflowResolution(capability, []);
        }
    }
}
