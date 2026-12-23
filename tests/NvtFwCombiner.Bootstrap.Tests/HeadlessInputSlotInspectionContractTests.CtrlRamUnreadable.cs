// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises unreadable CtrlRAM selections through the production inspection host.</summary>
public sealed partial class HeadlessInputSlotInspectionContractTests
{
    /// <summary>A missing replacement must not erase the readable Base or the other replacement's health.</summary>
    [Fact]
    public void CtrlRamStandardUnreadableReplacementPublishesEverySelectedSlot()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: false);
        byte[] normal = [0xA5];

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: true),
            new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null, ["normal.bin"] = normal });

        Assert.Collection(results,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null),
            result => AssertCtrlRamSlot(result, "normal", "replace-ctrlram-normal",
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, normal, normal));
        AssertCtrlRamErrorBatchCannotBuild(results);
    }

    /// <summary>A selected but unreadable sole replacement is not a Base-only discovery request.</summary>
    [Fact]
    public void CtrlRamSoleUnreadableReplacementPublishesBaseAndReplacement()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: false);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: false),
            new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null });

        Assert.Collection(results,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null));
        AssertCtrlRamErrorBatchCannotBuild(results);
    }

    /// <summary>AB auto-discovery must keep its readable Reference health when a shared source is unreadable.</summary>
    [Fact]
    public void CtrlRamAbUnreadableReplacementPublishesReferenceAndReplacement()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: true);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: false),
            new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null });

        Assert.Collection(results,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null));
        AssertCtrlRamErrorBatchCannotBuild(results);
    }

    /// <summary>Two unreadable replacements receive two independent typed errors and preserve Base health.</summary>
    [Fact]
    public void CtrlRamTwoUnreadableReplacementsPublishBothErrors()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: false);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: true),
            new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null, ["normal.bin"] = null });

        Assert.Collection(results,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null),
            result => AssertCtrlRamSlot(result, "normal", "replace-ctrlram-normal",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null));
        AssertCtrlRamErrorBatchCannotBuild(results);
    }

    /// <summary>Another validation issue beside an unreadable peer preserves the strict empty-status refusal.</summary>
    [Fact]
    public void CtrlRamEmptyReplacementAndUnreadablePeerRetainCompilationIssues()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: false);
        byte[] empty = [];

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: true),
            new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null, ["normal.bin"] = empty });

        Assert.Equal(3, results.Count);
        Assert.All(results, static result =>
        {
            Assert.Null(result.Inspection.InputSlotStatus);
            Assert.Null(result.Inspection.InputSlotCatalog);
            Assert.Equal(CtrlRamBaseDiscoveryReadiness.NotApplicable, result.Inspection.CtrlRamBaseDiscoveryReadiness);
        });
        Assert.Equal(
            [CompositionPlanningIssueCodes.InputArtifactReadFailed, CompositionIssueCodes.InputAddressSpaceLengthMismatch],
            results[0].Inspection.AuthoringCompilationIssues.Select(static issue => issue.Code));
        Assert.Equal(["replace-ctrlram-nf", "replace-ctrlram-normal"],
            results[0].Inspection.AuthoringCompilationIssues.Select(static issue => issue.OperationId));
        Assert.Equal(
            ["CtrlRAM source 'NF_Ctrlram.bin' does not exist.", "CtrlRAM source 'Normal_Ctrlram.bin' must not be empty."],
            results[0].Inspection.AuthoringCompilationIssues.Select(static issue => issue.Message));
        Assert.All(results.Skip(1), static result => Assert.Empty(result.Inspection.AuthoringCompilationIssues));
        CtrlRamBaseInspection inspection = Assert.IsType<CtrlRamBaseInspection>(results[0].Inspection.CtrlRamBaseInspection);
        Assert.Equal(CtrlRamBaseKind.StandardFlash, inspection.Kind);
        AssertBaseTpSvnRetained(results[0].Inspection, inspection);
    }

    /// <summary>Unreadable Base retains the existing compilation refusal without inventing Base discovery or health.</summary>
    [Fact]
    public void CtrlRamUnreadableBaseRetainsExistingCompilationIssues()
    {
        ReloadCatalog();

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: false),
            new(StringComparer.Ordinal) { ["base.bin"] = null, ["nf.bin"] = [0xA5] });

        Assert.Equal(2, results.Count);
        Assert.All(results, static result =>
        {
            Assert.Null(result.Inspection.InputSlotStatus);
            Assert.Null(result.Inspection.InputSlotCatalog);
            Assert.Null(result.Inspection.CtrlRamBaseInspection);
            Assert.Equal(CtrlRamBaseDiscoveryReadiness.NotApplicable, result.Inspection.CtrlRamBaseDiscoveryReadiness);
        });
        Assert.Equal(
            [CompositionPlanningIssueCodes.InputArtifactReadFailed,
             CompositionPlanningIssueCodes.ReplaceCtrlRamNoMappedRegion,
             CompositionPlanningIssueCodes.ReplaceCtrlRamSourceUnavailable,
             CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput],
            results[0].Inspection.AuthoringCompilationIssues.Select(static issue => issue.Code));
        Assert.Equal(
            [CompositionSlotIds.ReplaceBase, ExperienceIds.CtrlRamReplace, "replace-ctrlram-nf", ExperienceIds.CtrlRamReplace],
            results[0].Inspection.AuthoringCompilationIssues.Select(static issue => issue.OperationId));
        Assert.Empty(results[1].Inspection.AuthoringCompilationIssues);
        Assert.Null(results[0].Inspection.FileStamp);
    }

    /// <summary>Base classification and a single physical read per selected path already survive replacement failure.</summary>
    [Theory]
    [InlineData(false, false, CtrlRamBaseKind.StandardFlash)]
    [InlineData(false, true, CtrlRamBaseKind.StandardFlash)]
    [InlineData(true, false, CtrlRamBaseKind.AbFlash)]
    [InlineData(true, true, CtrlRamBaseKind.AbFlash)]
    public void CtrlRamUnreadableSelectionsRetainBaseFactsAndReadEachPathOnce(
        bool ab, bool normalUnreadable, CtrlRamBaseKind expectedKind)
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab);
        Dictionary<string, int> reads = new(StringComparer.Ordinal);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            CtrlRamInspectionInputs(includeNormal: true),
            new(StringComparer.Ordinal)
            {
                ["base.bin"] = reference,
                ["nf.bin"] = null,
                ["normal.bin"] = normalUnreadable ? null : [0xA5],
            }, reads: reads);

        Assert.Equal(3, reads.Count);
        Assert.Equal(1, reads["base.bin"]);
        Assert.Equal(1, reads["nf.bin"]);
        Assert.Equal(1, reads["normal.bin"]);
        CtrlRamBaseInspection inspection = Assert.IsType<CtrlRamBaseInspection>(results[0].Inspection.CtrlRamBaseInspection);
        Assert.Equal(expectedKind, inspection.Kind);
        Assert.Equal(FileStamp.FromBytes(reference), inspection.ReferenceStamp);
        Assert.Empty(inspection.Issues);
        Assert.Equal(CtrlRamBaseDiscoveryReadiness.NotApplicable, results[0].Inspection.CtrlRamBaseDiscoveryReadiness);
        AssertBaseTpSvnRetained(results[0].Inspection, inspection);
    }

    /// <summary>A retained exact capability already publishes terminal per-slot errors, adopts them, and blocks Build.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CtrlRamRetainedExactCapabilityAlreadyPublishesUnreadableSlotAndBlocksBuild(bool ab)
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab);
        byte[] nf = [0xA5];
        FirmwareInspectionSnapshotInput[] inputs = CtrlRamInspectionInputs(includeNormal: false);
        IReadOnlyList<FirmwareInspectionSnapshotResult> healthy = InspectCtrlRamSelections(
            inputs, new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = nf });
        AuthoringCapabilityCatalogSnapshot originalCatalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(healthy[0].Inspection.InputSlotCatalog);
        ResolvedCapability exact = Assert.IsType<ResolvedCapability>(Assert.Single(originalCatalog.Routes).ExactCapability);
        FirmwareInspectionSnapshotInput[] retained = [.. inputs.Select(input => input with { ExactCapability = exact })];
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            retained, new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null });
        AuthoringSessionTransitionResult adopted = _host.Services.CtrlRamAuthoring.AdoptInspectedBatch(
            session, results[0].Inspection.InputSlotCatalog!,
            [.. results.Select(result => Assert.IsType<AuthoringInputSlotStatus>(result.Inspection.InputSlotStatus))],
            results[0].Inspection.CtrlRamBaseInspection);

        Assert.Collection(results,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null));
        Assert.True(adopted.Succeeded, adopted.Issue?.Message);
        ActiveSessionSnapshot snapshot = Assert.IsType<ActiveSessionSnapshot>(adopted.Snapshot);
        Assert.Same(exact, snapshot.ExactCapability);
        AuthoringDerivedPublication publication = Assert.Single(snapshot.DerivedPublications);
        Assert.Equal(AuthoringDerivedResultKind.Inspection, publication.Kind);
        Assert.Equal(exact.CompiledComposition.CompilationFingerprint, publication.CompilationFingerprint);
        Assert.Same(exact, snapshot.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection));
        Assert.False(snapshot.HasCurrentInputInspection);
        Assert.False(CapabilityActionReadinessResolver.ResolveBuildAvailability(snapshot, ExperienceIds.CtrlRamReplace).IsAvailable);
        AssertBaseTpSvnRetained(results[0].Inspection, results[0].Inspection.CtrlRamBaseInspection!);
    }

    /// <summary>The existing exact inspector distinguishes an empty readable source from an unreadable source.</summary>
    [Fact]
    public void CtrlRamRetainedExactCapabilityKeepsContentErrorBesideUnreadableSlot()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: false);
        FirmwareInspectionSnapshotInput[] inputs = CtrlRamInspectionInputs(includeNormal: true);
        IReadOnlyList<FirmwareInspectionSnapshotResult> healthy = InspectCtrlRamSelections(
            inputs, new(StringComparer.Ordinal)
            {
                ["base.bin"] = reference,
                ["nf.bin"] = [0xA5],
                ["normal.bin"] = [0xA5],
            });
        ResolvedCapability exact = Assert.IsType<ResolvedCapability>(
            Assert.Single(healthy[0].Inspection.InputSlotCatalog!.Routes).ExactCapability);
        FirmwareInspectionSnapshotInput[] retained = [.. inputs.Select(input => input with { ExactCapability = exact })];
        byte[] empty = [];

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            retained, new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null, ["normal.bin"] = empty });

        Assert.Collection(results,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, InputArtifactInspectionIssueCodes.SourceUnreadable, true,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, null, null),
            result => AssertCtrlRamSlot(result, "normal", "replace-ctrlram-normal",
                AuthoringSlotLifecycle.Error, CompositionIssueCodes.InputAddressSpaceLengthMismatch, true,
                CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, empty, null));
    }

    private IReadOnlyList<FirmwareInspectionSnapshotResult> InspectCtrlRamSelections(
        FirmwareInspectionSnapshotInput[] inputs,
        Dictionary<string, byte[]?> images,
        Dictionary<string, int>? reads = null)
    {
        reads ??= new(StringComparer.Ordinal);
        return BuiltInFirmwareInspection.InspectFirmwareBatch(_host.Canonical, "NT51929", FirmwareInspectionWorkflow.CtrlRamReplace, inputs, path =>
        {
            reads[path] = reads.GetValueOrDefault(path) + 1;
            return images[path];
        });
    }

    private void AssertCtrlRamErrorBatchCannotBuild(IReadOnlyList<FirmwareInspectionSnapshotResult> results)
    {
        AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(results[0].Inspection.InputSlotCatalog);
        Assert.All(results, result => Assert.Same(catalog, result.Inspection.InputSlotCatalog));
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        AuthoringSessionTransitionResult adopted = _host.Services.CtrlRamAuthoring.AdoptInspectedBatch(
            session, catalog,
            [.. results.Select(result => Assert.IsType<AuthoringInputSlotStatus>(result.Inspection.InputSlotStatus))],
            results[0].Inspection.CtrlRamBaseInspection);
        Assert.True(adopted.Succeeded, adopted.Issue?.Message);
        ActiveSessionSnapshot snapshot = Assert.IsType<ActiveSessionSnapshot>(adopted.Snapshot);
        ResolvedCapability exact = Assert.IsType<ResolvedCapability>(snapshot.ExactCapability);
        Assert.Equal(CompiledCompositionEligibility.InputInspectionOnly, exact.CompiledComposition.Eligibility);
        Assert.False(snapshot.ExecutionAdmitted);
        Assert.Equal(AuthoringDerivedResultKind.Inspection, Assert.Single(snapshot.DerivedPublications).Kind);
        Assert.NotNull(snapshot.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection));
        Assert.Contains(snapshot.InputSlotStatuses, static status => status.BlocksBuild);
        Assert.False(snapshot.HasCurrentInputInspection);
        Assert.False(CapabilityActionReadinessResolver.ResolveBuildAvailability(snapshot, ExperienceIds.CtrlRamReplace).IsAvailable);
        AssertBaseTpSvnRetained(results[0].Inspection, results[0].Inspection.CtrlRamBaseInspection!);
    }

    private static FirmwareInspectionSnapshotInput[] CtrlRamInspectionInputs(bool includeNormal)
    {
        FirmwareInspectionSnapshotInput[] required =
        [
            new("base", "base.bin", CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                AuthoringRevision: 1, AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
            new("nf", "nf.bin", AuthoringRevision: 1, AddressSpaceId: "replace-ctrlram-nf"),
        ];
        return includeNormal
            ? [.. required, new FirmwareInspectionSnapshotInput("normal", "normal.bin", AuthoringRevision: 1,
                AddressSpaceId: "replace-ctrlram-normal")]
            : required;
    }

    private static byte[] ReadCtrlRamInspectionReference(bool ab)
    {
        // Existing owner-approved public Golden references; replacement bytes are synthetic.
        string path = ab
            ? CanonicalGoldenTestData.ArtifactPath("ab-merge", "NT51929", "expected-output", "t05-d06")
            : CanonicalGoldenTestData.ArtifactPath("standard-merge", "NT51929", "expected-output", caseId: "nt51929-gen-flash");
        using FileStream stream = File.OpenRead(path);
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    private static void AssertCtrlRamSlot(
        FirmwareInspectionSnapshotResult result, string inspectionId, string slotId,
        AuthoringSlotLifecycle lifecycle, string issueCode, bool blocksBuild,
        CompiledInputArtifactInspectionNextAction nextAction, byte[]? source, byte[]? accepted,
        string? expectedPath = null)
    {
        Assert.Equal(inspectionId, result.InspectionId);
        Assert.Empty(result.Inspection.AuthoringCompilationIssues);
        Assert.Equal(CtrlRamBaseDiscoveryReadiness.NotApplicable, result.Inspection.CtrlRamBaseDiscoveryReadiness);
        AuthoringInputSlotStatus status = Assert.IsType<AuthoringInputSlotStatus>(result.Inspection.InputSlotStatus);
        AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(result.Inspection.InputSlotCatalog);
        AuthoringCapabilityRoute route = Assert.Single(catalog.Routes);
        Assert.NotNull(route.ExactCapability);
        Assert.NotNull(route.CompilationFingerprint);
        Assert.Equal(route.Identity.RouteId, status.RouteId);
        Assert.Equal(catalog.ResolutionToken, status.ResolutionToken);
        Assert.Equal(route.CapabilityFingerprint, status.CapabilityFingerprint);
        Assert.Equal(route.CompilationFingerprint, status.CompilationFingerprint);
        Assert.Equal(ExperienceIds.CtrlRamReplace, status.WorkflowId);
        Assert.Equal(new AuthoringRevision(1), status.AuthoringRevision);
        Assert.Equal(slotId, status.SlotId);
        Assert.Equal(slotId, status.AddressSpaceId);
        Assert.Equal(expectedPath ?? (inspectionId + ".bin"), status.SelectedPathHint);
        Assert.True(status.SelectionReadiness.IsSelected);
        Assert.Equal(ResolvedChildReadiness.Ready, status.Readiness);
        Assert.True(status.CanSelect);
        Assert.Null(status.SelectionReadiness.IssueCode);
        Assert.Null(status.SelectionReadiness.Reason);
        Assert.Null(status.ReadinessNextAction);
        Assert.Equal(lifecycle, status.InspectionLifecycle);
        Assert.True(status.IsTerminal);
        Assert.Equal(issueCode, status.InspectionIssueCode);
        Assert.Equal(nextAction, status.InspectionNextAction);
        Assert.Equal(blocksBuild, status.BlocksBuild);
        FileStamp? expectedStamp = source is null ? null : FileStamp.FromBytes(source);
        Assert.Equal(expectedStamp, status.FileStamp);
        Assert.Equal(source is not null, status.Inspection is not null);
        Assert.Null(status.CapturedSource);
        Assert.Null(status.ConfigurationBlocker);
        Assert.Empty(status.InspectionAdvisories);
        if (status.Inspection is { } inspection)
        {
            Assert.Equal(slotId, inspection.AddressSpaceId);
            Assert.Equal(source!.LongLength, inspection.ActualLength);
            Assert.Equal(expectedStamp!.Value.Sha256, inspection.ActualSha256);
            Assert.Equal(issueCode, inspection.IssueCode);
            Assert.Equal(nextAction, inspection.NextAction);
            Assert.Equal(blocksBuild, inspection.BlocksBuild);
            Assert.Equal(blocksBuild ? CompiledInputArtifactInspectionSeverity.Blocking : CompiledInputArtifactInspectionSeverity.Valid,
                inspection.Severity);
        }
        if (accepted is null)
        {
            Assert.True(status.AcceptedBytes is null);
        }
        else
        {
            GoldenAssert.AssertEqualsGolden(accepted, Assert.IsType<ReadOnlyMemory<byte>>(status.AcceptedBytes).ToArray());
        }
    }

    private static void AssertBaseTpSvnRetained(FirmwareInspectionSnapshot snapshot, CtrlRamBaseInspection inspection)
    {
        Assert.Same(inspection.StandardTpSvn, snapshot.StandardTpSvn);
        if (snapshot.InputSlotStatus is not { } status)
        {
            return;
        }
        string?[] expectedRegions = inspection.StandardTpSvn is not null
            ? [null] : [.. inspection.Banks.Select(static bank => bank.BankId)];
        TpSvnObservation?[] expectedObservations = inspection.StandardTpSvn is { } standard
            ? [standard] : [.. inspection.Banks.Select(static bank => bank.TpSvn)];
        Assert.Equal(expectedRegions, status.TpSvnObservations.Select(static observation => observation.RegionId));
        Assert.Equal(expectedObservations, status.TpSvnObservations.Select(static observation => observation.Observation));
    }
}
