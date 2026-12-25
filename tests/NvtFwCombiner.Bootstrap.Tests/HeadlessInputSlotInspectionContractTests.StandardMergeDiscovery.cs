using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class HeadlessInputSlotInspectionContractTests
{
    /// <summary>Replacing TP content at the same length recompiles before adopting a complete inspection.</summary>
    [Fact]
    public void Nt51950ReplacedTpCaptureRevokesAndRenewsExactInspection()
    {
        ReloadCatalog();
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x40000];
        WritePositiveTpBackup(tp, backupStart: 0x36000);
        CompiledAuthoringSessionPreparation prepared = _host.Services.StandardMergeAuthoring.PrepareSession(
            session, "NT51950",
            [
                new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.DpInput, "dp.bin", dp),
                new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.TpInput, "tp.bin", tp),
            ]);
        Assert.True(prepared.Succeeded, FormatIssues(prepared.Issues));
        byte[] replacement = [.. tp];
        replacement[0x36000] = 0x82;
        replacement[0x36001] = 0x7D;
        Assert.True(session.SetSlotFile(CompositionAddressSpaceIds.TpInput, "replacement.bin", null).Succeeded);
        string[] selected = [CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput];
        CompiledAuthoringSelectionSnapshot discovery = _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
            "NT51950", selected,
            new Dictionary<string, FileStamp> { [CompositionAddressSpaceIds.DpInput] = FileStamp.FromBytes(dp) },
            session.CurrentAuthoringRevision, session.CurrentSnapshot);
        Assert.Null(Assert.Single(discovery.Catalog.Routes).CompilationFingerprint);
        Assert.True(session.Activate(discovery).Succeeded);
        AuthoringSlotInspectionBatchStartResult started = session.BeginSlotFileInspections(
            new Dictionary<string, string>
            {
                [CompositionAddressSpaceIds.DpInput] = "dp.bin",
                [CompositionAddressSpaceIds.TpInput] = "replacement.bin",
            });
        Assert.True(started.Succeeded, started.Issue?.Message);
        IReadOnlyList<FirmwareInspectionSnapshotResult> inspected = BuiltInFirmwareInspection.InspectFirmwareBatch(
            _host.Canonical, "NT51950", FirmwareInspectionWorkflow.StandardMerge,
            [
                new FirmwareInspectionSnapshotInput("dp", "dp.bin", AuthoringRevision: started.Snapshot!.AuthoringRevision.Value,
                    AddressSpaceId: CompositionAddressSpaceIds.DpInput, ExactCapability: started.Snapshot.ExactCapability),
                new FirmwareInspectionSnapshotInput("tp", "replacement.bin", AuthoringRevision: started.Snapshot.AuthoringRevision.Value,
                    AddressSpaceId: CompositionAddressSpaceIds.TpInput, ExactCapability: started.Snapshot.ExactCapability),
            ],
            path => path == "dp.bin" ? dp : replacement);
        AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(
            inspected[0].Inspection.InputSlotCatalog);
        Dictionary<string, AuthoringInputSlotStatus> statuses = inspected.ToDictionary(
            static item => item.Inspection.InputSlotStatus!.SlotId, static item => item.Inspection.InputSlotStatus!, StringComparer.Ordinal);
        AuthoringSessionTransitionResult completed = session.TryCompleteSlotFileInspectionBatch(catalog, started.Leases, statuses);
        Assert.True(completed.Succeeded, completed.Issue?.Message);
        Assert.True(completed.Snapshot!.HasCurrentInputInspection);
        Assert.Equal(FileStamp.FromBytes(replacement), statuses[CompositionAddressSpaceIds.TpInput].FileStamp);
        Assert.NotEqual(prepared.Snapshot!.CompilationFingerprint, completed.Snapshot.CompilationFingerprint);
    }

    /// <summary>Every reviewed NT51950 capacity may resolve atomically from one discovery lease.</summary>
    [Theory]
    [InlineData(0x40000, "nt51950-standard-merge-256k")]
    [InlineData(0x80000, "nt51950-standard-merge-512k")]
    [InlineData(0x100000, "nt51950-standard-merge-1024k")]
    public void Nt51950DiscoveryLeaseResolvesOnlyReviewedExactCapacity(
        int dpLength,
        string expectedMapVariant)
    {
        ReloadCatalog();
        const string path = "dp.bin";
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSelectionSnapshot discovery =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950",
                [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1));
        Assert.True(discovery.Slots.Single(static slot =>
            slot.SlotId == CompositionAddressSpaceIds.DpInput).CanSelect);
        Assert.False(discovery.Slots.Single(static slot =>
            slot.SlotId == CompositionAddressSpaceIds.TpInput).CanSelect);
        AuthoringSessionTransitionResult activated = session.Activate(discovery.Catalog);
        Assert.True(activated.Succeeded, activated.Issue?.Message);
        ReviewedDiscoveryTransition proof = Assert.IsType<ReviewedDiscoveryTransition>(
            Assert.Single(discovery.Catalog.Routes).DiscoveryTransition);
        Assert.Equal(3, proof.AllowedExactMembers.Count);
        AuthoringSlotInspectionStartResult started = session.BeginSlotFileInspection(
            CompositionAddressSpaceIds.DpInput,
            path);
        Assert.True(started.Succeeded, started.Issue?.Message);

        FirmwareInspectionSnapshot inspection = Assert.Single(
            BuiltInFirmwareInspection.InspectFirmwareBatch(_host.Canonical,
                "NT51950", FirmwareInspectionWorkflow.StandardMerge,
                [new FirmwareInspectionSnapshotInput(
                    "dp",
                    path,
                    AuthoringRevision: started.Snapshot!.AuthoringRevision.Value,
                    AddressSpaceId: CompositionAddressSpaceIds.DpInput)],
                _ => new byte[dpLength])).Inspection;
        AuthoringCapabilityCatalogSnapshot exactCatalog =
            Assert.IsType<AuthoringCapabilityCatalogSnapshot>(inspection.InputSlotCatalog);
        AuthoringInputSlotStatus status =
            Assert.IsType<AuthoringInputSlotStatus>(inspection.InputSlotStatus);
        AuthoringRevision completionRevision = started.Snapshot.AuthoringRevision;

        AuthoringSessionTransitionResult completed = session.TryCompleteSlotFileInspectionBatch(
            exactCatalog,
            [started.Lease!],
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal)
            {
                [status.SlotId] = status,
            });

        Assert.True(completed.Succeeded, completed.Issue?.Message);
        Assert.Equal(completionRevision, completed.Snapshot!.AuthoringRevision);
        Assert.Equal(expectedMapVariant, completed.Snapshot.SelectedMapVariant);
        Assert.NotNull(completed.Snapshot.CompilationFingerprint);
        Assert.True(status.IsTerminal);

        CompiledAuthoringSelectionSnapshot retained =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950",
                [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal)
                {
                    [CompositionAddressSpaceIds.DpInput] = status.FileStamp!.Value,
                },
                completed.Snapshot.AuthoringRevision,
                completed.Snapshot);
        Assert.True(retained.Slots.Single(static slot =>
            slot.SlotId == CompositionAddressSpaceIds.TpInput).CanSelect);
        Assert.Equal(completed.Snapshot.CompilationFingerprint,
            Assert.Single(retained.Catalog.Routes).CompilationFingerprint);

        CompiledAuthoringSelectionSnapshot missingDpStamp =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950", [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                completed.Snapshot.AuthoringRevision, completed.Snapshot);
        Assert.False(missingDpStamp.Slots.Single(static slot =>
            slot.SlotId == CompositionAddressSpaceIds.TpInput).CanSelect);
        Assert.Null(Assert.Single(missingDpStamp.Catalog.Routes).CompilationFingerprint);

        CompiledAuthoringSelectionSnapshot differentDpStamp =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950", [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal)
                {
                    [CompositionAddressSpaceIds.DpInput] = new FileStamp(
                        status.FileStamp.Value.AcceptedLength, new string('a', 64)),
                },
                completed.Snapshot.AuthoringRevision, completed.Snapshot);
        Assert.False(differentDpStamp.Slots.Single(static slot =>
            slot.SlotId == CompositionAddressSpaceIds.TpInput).CanSelect);
        Assert.Null(Assert.Single(differentDpStamp.Catalog.Routes).CompilationFingerprint);
    }

    /// <summary>A same-publication catalog still cannot invent a route or alter a reviewed capability.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nt51950DiscoveryLeaseRejectsUnreviewedExactIdentity(bool alterCapability)
    {
        ReloadCatalog();
        const string path = "dp.bin";
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSelectionSnapshot discovery =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950",
                [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1));
        Assert.True(session.Activate(discovery.Catalog).Succeeded);
        AuthoringSlotInspectionStartResult started = session.BeginSlotFileInspection(
            CompositionAddressSpaceIds.DpInput,
            path);
        ReviewedDiscoveryTransition proof = Assert.IsType<ReviewedDiscoveryTransition>(
            Assert.Single(discovery.Catalog.Routes).DiscoveryTransition);
        FirmwareInspectionSnapshot reviewed = InspectStandardMergeInput(
            "NT51950",
            path,
            started.Snapshot!.AuthoringRevision,
            0x40000);
        AuthoringCapabilityRoute reviewedRoute = Assert.Single(reviewed.InputSlotCatalog!.Routes);
        CapabilityRouteIdentity identity = alterCapability
            ? reviewedRoute.Identity
            : new CapabilityRouteIdentity(
                "NT51950",
                ExperienceIds.StandardMerge,
                "selector-free",
                "forged-map");
        string capabilityFingerprint = alterCapability
            ? new string('b', 64)
            : reviewedRoute.CapabilityFingerprint;
        var forgedRoute = new AuthoringCapabilityRoute(
            identity,
            capabilityFingerprint,
            executionAdmitted: true,
            [new AuthoringSlotDefinitionReference(CompositionAddressSpaceIds.DpInput)],
            reviewedRoute.CompilationFingerprint,
            proof);
        var forgedCatalog = new AuthoringCapabilityCatalogSnapshot(
            ExperienceIds.StandardMerge,
            discovery.Catalog.ResolutionToken,
            [forgedRoute]);
        AuthoringInputSlotStatus forgedStatus = StatusForRoute(
            forgedCatalog,
            forgedRoute,
            started.Snapshot.AuthoringRevision,
            path);
        ActiveSessionSnapshot beforeCompletion = session.CurrentSnapshot!;

        AuthoringSessionTransitionResult completed = session.TryCompleteSlotFileInspectionBatch(
            forgedCatalog,
            [started.Lease!],
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal)
            {
                [forgedStatus.SlotId] = forgedStatus,
            });

        AssertStaleWithoutPublication(session, beforeCompletion, completed);
    }

    /// <summary>An exact lease cannot cross to another member of the reviewed discovery set.</summary>
    [Fact]
    public void Nt51950ExactLeaseRejectsAnotherReviewedCapacity()
    {
        ReloadCatalog();
        const string firstPath = "dp-256.bin";
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSelectionSnapshot discovery =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950",
                [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1));
        Assert.True(session.Activate(discovery.Catalog).Succeeded);
        AuthoringSlotInspectionStartResult discoveryStart = session.BeginSlotFileInspection(
            CompositionAddressSpaceIds.DpInput,
            firstPath);
        FirmwareInspectionSnapshot first = InspectStandardMergeInput(
            "NT51950",
            firstPath,
            discoveryStart.Snapshot!.AuthoringRevision,
            0x40000);
        AuthoringSessionTransitionResult firstCompletion = session.TryCompleteSlotFileInspectionBatch(
            first.InputSlotCatalog!,
            [discoveryStart.Lease!],
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal)
            {
                [first.InputSlotStatus!.SlotId] = first.InputSlotStatus,
            });
        Assert.True(firstCompletion.Succeeded, firstCompletion.Issue?.Message);

        const string secondPath = "dp-512.bin";
        AuthoringSlotInspectionStartResult exactStart = session.BeginSlotFileInspection(
            CompositionAddressSpaceIds.DpInput,
            secondPath);
        FirmwareInspectionSnapshot second = InspectStandardMergeInput(
            "NT51950",
            secondPath,
            exactStart.Snapshot!.AuthoringRevision,
            0x80000);
        ActiveSessionSnapshot beforeCompletion = session.CurrentSnapshot!;

        AuthoringSessionTransitionResult secondCompletion = session.TryCompleteSlotFileInspectionBatch(
            second.InputSlotCatalog!,
            [exactStart.Lease!],
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal)
            {
                [second.InputSlotStatus!.SlotId] = second.InputSlotStatus,
            });

        AssertStaleWithoutPublication(session, beforeCompletion, secondCompletion);
    }

    /// <summary>A canonical catalog reload invalidates an older discovery transition.</summary>
    [Fact]
    public void Nt51950DiscoveryLeaseRejectsCatalogReload()
    {
        ReloadCatalog();
        const string path = "dp.bin";
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSelectionSnapshot discovery =
            _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
                "NT51950",
                [CompositionAddressSpaceIds.DpInput],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1));
        Assert.True(session.Activate(discovery.Catalog).Succeeded);
        AuthoringSlotInspectionStartResult started = session.BeginSlotFileInspection(
            CompositionAddressSpaceIds.DpInput,
            path);
        ReloadCatalog();
        FirmwareInspectionSnapshot reloaded = InspectStandardMergeInput(
            "NT51950",
            path,
            started.Snapshot!.AuthoringRevision,
            0x40000);
        Assert.NotEqual(
            discovery.Catalog.ResolutionToken,
            reloaded.InputSlotCatalog!.ResolutionToken);
        ActiveSessionSnapshot beforeCompletion = session.CurrentSnapshot!;

        AuthoringSessionTransitionResult completed = session.TryCompleteSlotFileInspectionBatch(
            reloaded.InputSlotCatalog,
            [started.Lease!],
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal)
            {
                [reloaded.InputSlotStatus!.SlotId] = reloaded.InputSlotStatus,
            });

        AssertStaleWithoutPublication(session, beforeCompletion, completed);
    }
}
