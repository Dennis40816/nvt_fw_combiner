// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Checks inspection-only CtrlRAM capability isolation and repair through the production host.</summary>
public sealed partial class HeadlessInputSlotInspectionContractTests
{
    /// <summary>Fully captured Standard and AB selections retain ordinary execution identity during inspection resolution.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CtrlRamFullyCapturedInspectionResolutionMatchesExecution(bool ab)
    {
        ReloadCatalog();
        Dictionary<string, string> paths = CtrlRamRepairPaths();
        paths["replace-ctrlram-normal"] = string.Empty;
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = ReadCtrlRamInspectionReference(ab),
            ["replace-ctrlram-nf"] = [0xA5],
        };
        CtrlRamAuthoringDraftState? draft = ab ? new AbCtrlRamDraftState() : null;
        BuiltInCtrlRamAuthoringAdapter adapter = new(CompositionHostServices.CreateBuiltInFirmwareSource(), _host.Canonical.Catalog, _host.Canonical.Projection);

        CtrlRamAuthoringCompilation strict = adapter.Resolve("NT51929", "single", paths, draft, bytes);
        CtrlRamAuthoringCompilation inspection = adapter.ResolveForInspection("NT51929", "single", paths, draft, bytes);

        Assert.Empty(strict.Issues);
        Assert.Empty(inspection.Issues);
        ResolvedCapability executable = Assert.IsType<ResolvedCapability>(strict.Capability);
        ResolvedCapability inspected = Assert.IsType<ResolvedCapability>(inspection.Capability);
        Assert.True(executable.ExecutionAdmitted);
        Assert.True(inspected.ExecutionAdmitted);
        Assert.Equal(executable.CapabilityFingerprint, inspected.CapabilityFingerprint);
        Assert.Equal(executable.CompiledComposition.Eligibility, inspected.CompiledComposition.Eligibility);
        Assert.Equal(executable.CompiledComposition.CompilationFingerprint, inspected.CompiledComposition.CompilationFingerprint);
        Assert.Equal(strict.ExpectedPaths, inspection.ExpectedPaths);
    }

    /// <summary>An unreadable A source cannot hide a separate B-only Common FW refusal behind inspection fallback.</summary>
    [Fact]
    public void CtrlRamAbUnreadableReplacementAndBankBVersionIssueKeepStrictRefusal()
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: true);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference.AsSpan(0x40000), out FirmwareConfigMetadata bankB));
        reference.AsSpan(checked(0x40000 + (int)bankB.StructureStart) + FirmwareConfigLayout.CommonFwMajorVersionOffset, 3).Clear();
        Dictionary<string, string> paths = CtrlRamRepairPaths();
        Dictionary<string, byte[]> captured = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
        };
        BuiltInCtrlRamAuthoringAdapter adapter = new(CompositionHostServices.CreateBuiltInFirmwareSource(), _host.Canonical.Catalog, _host.Canonical.Projection);
        AbCtrlRamDraftState draft = new();
        CtrlRamAuthoringCompilation strict = adapter.Resolve("NT51929", "single", paths, draft, captured);
        CtrlRamAuthoringCompilation inspection = adapter.ResolveForInspection("NT51929", "single", paths, draft, captured);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(CtrlRamRepairInputs(),
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = null,
            });

        Assert.Null(strict.Capability);
        Assert.Null(inspection.Capability);
        CompositionIssue strictIssue = Assert.Single(strict.Issues);
        Assert.Equal(CompositionPlanningIssueCodes.InputArtifactReadFailed, strictIssue.Code);
        Assert.Equal("replace-ctrlram-nf", strictIssue.OperationId);
        Assert.Equal("a-bank: CtrlRAM source 'NF_Ctrlram.bin' does not exist.", strictIssue.Message);
        Assert.Equal(
            [CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
             CompositionPlanningIssueCodes.ReplaceCtrlRamNoMappedRegion,
             CompositionPlanningIssueCodes.ReplaceCtrlRamSourceUnavailable,
             CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput],
            inspection.Issues.Select(static issue => issue.Code));
        GoldenAssert.AssertValueEqualsGolden("b-bank: NT51929 Common FW 0.0.0 is below the minimum supported version 1.0.0.", inspection.Issues[0].Message);
        // The bank copy keeps the published reason that selects the localized sentence.
        Assert.Equal(["profile.v2.compile.common-fw-version-below-minimum", "b-bank"], inspection.Issues[0].Arguments);
        Assert.Equal(2, results.Count);
        Assert.All(results, static result =>
        {
            Assert.Null(result.Inspection.InputSlotStatus);
            Assert.Null(result.Inspection.InputSlotCatalog);
            Assert.Equal(CtrlRamBaseDiscoveryReadiness.NotApplicable, result.Inspection.CtrlRamBaseDiscoveryReadiness);
        });
        CompositionIssue retained = Assert.Single(results[0].Inspection.AuthoringCompilationIssues);
        Assert.Equal(CompositionPlanningIssueCodes.InputArtifactReadFailed, retained.Code);
        Assert.Equal("replace-ctrlram-nf", retained.OperationId);
        Assert.Equal("a-bank: CtrlRAM source 'NF_Ctrlram.bin' does not exist.", retained.Message);
        Assert.Equal("error", retained.Severity);
        Assert.Empty(results[1].Inspection.AuthoringCompilationIssues);
        CtrlRamBaseInspection baseInspection = Assert.IsType<CtrlRamBaseInspection>(results[0].Inspection.CtrlRamBaseInspection);
        Assert.Equal(CtrlRamBaseKind.AbFlash, baseInspection.Kind);
        Assert.Empty(baseInspection.Issues);
        AssertBaseTpSvnRetained(results[0].Inspection, baseInspection);
    }

    /// <summary>An executable retained capability may publish a content Error, and readiness still refuses that session.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CtrlRamRetainedShortContentErrorIsAdoptedAndReadinessRefuses(int length)
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: false);
        Dictionary<string, string> paths = CtrlRamRepairPaths();
        FirmwareInspectionSnapshotInput[] inputs = CtrlRamRepairInputs();
        IReadOnlyList<FirmwareInspectionSnapshotResult> original = InspectCtrlRamSelections(inputs,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = [0xA5, 0x5A],
            });
        ResolvedCapability exact = CtrlRamBatchCapability(original);
        await AssertCtrlRamExecutableReadinessAsync(original, paths);
        byte[] shortSource = [.. Enumerable.Repeat((byte)0xA5, length)];
        FirmwareInspectionSnapshotInput[] retained = [.. inputs.Select(input => input with { ExactCapability = exact })];

        IReadOnlyList<FirmwareInspectionSnapshotResult> refused = InspectCtrlRamSelections(retained,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = shortSource,
            });
        ActiveSessionSnapshot snapshot = AdoptCtrlRamBatch(new AuthoringSessionState(ExperienceIds.CtrlRamReplace), refused);
        await AssertCtrlRamErrorReadinessRefusedAsync(paths, snapshot);

        Assert.Collection(refused,
            result => AssertCtrlRamSlot(result, "base", CompositionAddressSpaceIds.ReferenceBase,
                AuthoringSlotLifecycle.Verified, InputArtifactInspectionIssueCodes.Ready, false,
                CompiledInputArtifactInspectionNextAction.None, reference, reference, Path.GetFullPath("base.bin")),
            result => AssertCtrlRamSlot(result, "nf", "replace-ctrlram-nf",
                AuthoringSlotLifecycle.Error, CompositionIssueCodes.InputAddressSpaceLengthMismatch, true,
                CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, shortSource, null, Path.GetFullPath("nf.bin")));
        Assert.Same(exact, snapshot.ExactCapability);
        Assert.True(snapshot.ExecutionAdmitted);
        Assert.False(snapshot.HasCurrentInputInspection);
    }

    /// <summary>Each AB bank selection retains every selected slot and reads its shared paths once.</summary>
    [Theory]
    [InlineData(AbCtrlRamBankSelection.A, new string[] { "a-bank" })]
    [InlineData(AbCtrlRamBankSelection.B, new string[] { "b-bank" })]
    [InlineData(AbCtrlRamBankSelection.Both, new string[] { "a-bank", "b-bank" })]
    public void CtrlRamAbUnreadableReplacementKeepsSelectedBanks(
        AbCtrlRamBankSelection banks, string[] expectedBanks)
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab: true);
        byte[] normal = [0xA5];
        FirmwareInspectionSnapshotInput[] inputs = CtrlRamInspectionInputs(includeNormal: true);
        inputs[0] = inputs[0] with
        {
            CtrlRamRequest = new CtrlRamInspectionRequest("single", new AbCtrlRamDraftState(banks)),
        };
        Dictionary<string, int> reads = new(StringComparer.Ordinal);

        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(inputs,
            new(StringComparer.Ordinal) { ["base.bin"] = reference, ["nf.bin"] = null, ["normal.bin"] = normal }, reads);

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
        ResolvedCapability capability = CtrlRamBatchCapability(results);
        Assert.Equal(CompiledCompositionEligibility.InputInspectionOnly, capability.CompiledComposition.Eligibility);
        Assert.False(capability.ExecutionAdmitted);
        Assert.True(capability.CompiledComposition.IsV2BankReplaceInspection);
        Assert.False(capability.CompiledComposition.IsV2BankReplaceCandidate);
        Assert.Equal(0x1F90, capability.CompiledComposition.Plan.AddressSpaces.Single(static space =>
            space.AddressSpaceId == "replace-ctrlram-nf").Length);
        Assert.Equal(1, capability.CompiledComposition.Plan.AddressSpaces.Single(static space =>
            space.AddressSpaceId == "replace-ctrlram-normal").Length);
        IPhysicalCompilationContext physical = Assert.IsType<IPhysicalCompilationContext>(
            capability.CompiledComposition.V2Details.Provenance.Context, exactMatch: false);
        Assert.Equal(V2CompilationContextKind.RuntimeReferenceReplace, capability.CompiledComposition.V2Details.Provenance.Context.ContractFacts.Kind);
        IReferenceBankCompilationContext context = Assert.IsType<IReferenceBankCompilationContext>(physical.BankReference, exactMatch: false);
        Assert.Equal(expectedBanks, context.Banks.Select(static bank => bank.BankId));
        Assert.Equal(3, reads.Count);
        Assert.Equal(1, reads["base.bin"]);
        Assert.Equal(1, reads["nf.bin"]);
        Assert.Equal(1, reads["normal.bin"]);
        AssertCtrlRamErrorBatchCannotBuild(results);
    }

    /// <summary>Repair recompiles real lengths, replaces the inspection publication and matches a clean Build byte for byte.</summary>
    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(false, 0x1F90, 0x1F90)]
    [InlineData(false, 0x1F91, 0x1F90)]
    [InlineData(true, 1, 1)]
    [InlineData(true, 0x1F90, 0x1F90)]
    [InlineData(true, 0x1F91, 0x1F90)]
    public async Task CtrlRamRepairedSourceMatchesCleanCompilationAndBuild(bool ab, int length, int copiedLength)
    {
        ReloadCatalog();
        using var selected = TempWorkspace.Create("ctrlram-repaired-selection");
        byte[] reference = ReadCtrlRamInspectionReference(ab);
        Dictionary<string, string> paths = CtrlRamRepairPaths(selected);
        FirmwareInspectionSnapshotInput[] inputs = CtrlRamRepairInputs(selected);
        IReadOnlyList<FirmwareInspectionSnapshotResult> unreadable = InspectCtrlRamSelections(inputs,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = null,
            });
        ResolvedCapability inspectionOnly = CtrlRamBatchCapability(unreadable);
        AuthoringSessionState state = new(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot error = AdoptCtrlRamBatch(state, unreadable);
        AuthoringSessionState preparationState = new(ExperienceIds.CtrlRamReplace);
        _ = AdoptCtrlRamBatch(preparationState, unreadable);
        AuthoringDerivedPublication oldPublication = Assert.Single(error.DerivedPublications);
        Assert.Equal(CompiledCompositionEligibility.InputInspectionOnly, inspectionOnly.CompiledComposition.Eligibility);
        await AssertCtrlRamErrorReadinessRefusedAsync(paths, error);

        byte[] nf = [.. Enumerable.Repeat((byte)0xA5, length)];
        FirmwareInspectionSnapshotInput[] retained =
        [
            .. inputs.Select(input => input with { ExactCapability = inspectionOnly, AuthoringRevision = error.AuthoringRevision.Value }),
        ];
        IReadOnlyList<FirmwareInspectionSnapshotResult> repaired = InspectCtrlRamSelections(retained,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = nf,
            });
        ActiveSessionSnapshot adopted = AdoptCtrlRamBatch(state, repaired);
        IReadOnlyList<FirmwareInspectionSnapshotResult> clean = InspectCtrlRamSelections(inputs,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = nf,
            });

        ResolvedCapability repairedCapability = CtrlRamBatchCapability(repaired);
        Assert.NotSame(inspectionOnly, repairedCapability);
        Assert.NotEqual(inspectionOnly.CompiledComposition.CompilationFingerprint, repairedCapability.CompiledComposition.CompilationFingerprint);
        Assert.False(CompiledAuthoringWorkflowService.IsEquivalentExactCapability(inspectionOnly, repairedCapability));
        Assert.Same(repairedCapability, adopted.ExactCapability);
        Assert.Same(repairedCapability, adopted.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection));
        AuthoringDerivedPublication newPublication = Assert.Single(adopted.DerivedPublications);
        Assert.NotSame(oldPublication, newPublication);
        Assert.Equal(repairedCapability.CompiledComposition.CompilationFingerprint, newPublication.CompilationFingerprint);
        Assert.True(adopted.HasCurrentInputInspection);
        CapabilityActionReadinessSnapshot repairedReadiness = CtrlRamReadyDependencies(repairedCapability, adopted.AuthoringRevision);
        Assert.True(CapabilityActionReadinessResolver.ResolveBuildAvailability(
            adopted, ExperienceIds.CtrlRamReplace, repairedReadiness).IsAvailable);
        Assert.NotNull(await _host.Services.CtrlRamAuthoring.GetActionReadinessAsync(
            "NT51929", "single", paths, adopted, TestContext.Current.CancellationToken));
        AssertCtrlRamRepairHealth(repaired[1].Inspection.InputSlotStatus!, nf, copiedLength);
        AssertCtrlRamExecutableMatches(CtrlRamBatchCapability(clean), repairedCapability, ab, copiedLength);

        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-nf"] = nf,
        };
        ActiveSessionSnapshot prepared = PrepareCtrlRamRepair(paths, bytes, preparationState);
        ActiveSessionSnapshot cleanPrepared = PrepareCtrlRamRepair(paths, bytes);
        AssertCtrlRamExecutableMatches(repairedCapability, prepared.ExactCapability!, ab, copiedLength);
        AssertCtrlRamExecutableMatches(cleanPrepared.ExactCapability!, prepared.ExactCapability!, ab, copiedLength);
        _ = selected.Write("base.bin", reference);
        _ = selected.Write("nf.bin", nf);
        await AssertCtrlRamRepairBuildsAsync(adopted, prepared, cleanPrepared, reference, nf, ab, copiedLength);
    }

    /// <summary>Even healthy bytes under an inspection shape cannot authorize any execution or naming entry.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamInspectionOnlyCapabilityRefusesExecutionAndNaming(bool ab)
    {
        ReloadCatalog();
        byte[] reference = ReadCtrlRamInspectionReference(ab);
        Dictionary<string, string> paths = CtrlRamRepairPaths();
        FirmwareInspectionSnapshotInput[] inputs = CtrlRamRepairInputs();
        IReadOnlyList<FirmwareInspectionSnapshotResult> results = InspectCtrlRamSelections(
            inputs,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = null,
            });
        ResolvedCapability capability = CtrlRamBatchCapability(results);
        byte[] nf = new byte[0x1F90];
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-nf"] = nf,
        };
        BuiltInCtrlRamAuthoringAdapter adapter = new(CompositionHostServices.CreateBuiltInFirmwareSource(), _host.Canonical.Catalog, _host.Canonical.Projection);
        Assert.False(adapter.IsAcceptedCapability("NT51929", "single", paths,
            results[0].Inspection.CtrlRamBaseInspection!.EffectiveDraft, bytes, capability, out _, out _));
        Assert.False(capability.ExecutionAdmitted);
        _ = Assert.Throws<ArgumentException>(() => new CompositionRunRequest("inspection-only", capability.CompiledComposition,
            [], "result.bin", resolvedCapability: capability));
        IReadOnlyDictionary<string, AuthoringInputSlotStatus> statuses = AuthoringInputSlotInspectionService.InspectBatch(
            capability, new AuthoringRevision(1),
            new Dictionary<string, ReadOnlyMemory<byte>?>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.ReferenceBase] = reference,
                ["replace-ctrlram-nf"] = nf,
            }, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.ReferenceBase] = paths[CompositionSlotIds.ReplaceBase],
                ["replace-ctrlram-nf"] = paths["replace-ctrlram-nf"],
            });
        AuthoringSessionTransitionResult adopted = _host.Services.CtrlRamAuthoring.AdoptInspectedBatch(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), results[0].Inspection.InputSlotCatalog!,
            [.. statuses.Values], results[0].Inspection.CtrlRamBaseInspection);
        Assert.True(adopted.Succeeded, adopted.Issue?.Message);
        ActiveSessionSnapshot healthyShape = Assert.IsType<ActiveSessionSnapshot>(adopted.Snapshot);
        Assert.True(healthyShape.HasCurrentInputInspection);
        Assert.False(healthyShape.ExecutionAdmitted);
        AssertCtrlRamInspectionNamingRefused(capability, healthyShape, reference, nf);
        Assert.Null(await _host.Services.CtrlRamAuthoring.GetActionReadinessAsync(
            "NT51929", "single", paths, healthyShape, TestContext.Current.CancellationToken));
        IReadOnlyList<FirmwareInspectionSnapshotResult> executableResults = InspectCtrlRamSelections(inputs,
            new(StringComparer.Ordinal)
            {
                [paths[CompositionSlotIds.ReplaceBase]] = reference,
                [paths["replace-ctrlram-nf"]] = nf,
            });
        await AssertCtrlRamExecutableReadinessAsync(executableResults, paths);
        CapabilityActionReadinessSnapshot readiness = CtrlRamReadyDependencies(capability, healthyShape.AuthoringRevision);
        Assert.False(readiness.Preview.IsAvailable);
        Assert.False(readiness.Build.IsAvailable);
        Assert.Equal(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted, readiness.Preview.PrimaryBlocker!.Code);
        Assert.Equal(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted, readiness.Build.PrimaryBlocker!.Code);
        _ = Assert.Throws<InvalidOperationException>(() => AcceptedSessionExecutionInputs.RequireCapability(
            healthyShape, ExperienceIds.CtrlRamReplace, "NT51929", AuthoringDerivedResultKind.Inspection));
        InvalidOperationException refusedAdmission = Assert.Throws<InvalidOperationException>(() => AcceptedSessionExecutionInputs.Create(
            _host.Canonical.Catalog, healthyShape, capability, [], processorLease: null));
        Assert.Equal("Execution requires one current admitted inspection or validation publication.", refusedAdmission.Message);
        ICompositionExecution executor = _host.Services.CompositionExecution;
        _ = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            _ = await executor.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(healthyShape, new RunDestination.Preview(), actionReadiness: readiness),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        });
        _ = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            _ = await executor.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(healthyShape, new RunDestination.Loose(new OutputTarget.Automatic("output")), actionReadiness: readiness),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        });
    }

    private async Task AssertCtrlRamErrorReadinessRefusedAsync(
        IReadOnlyDictionary<string, string> paths, ActiveSessionSnapshot session)
    {
        Assert.Null(await _host.Services.CtrlRamAuthoring.GetActionReadinessAsync(
            "NT51929", "single", paths, session, TestContext.Current.CancellationToken));
    }

    private async Task AssertCtrlRamExecutableReadinessAsync(
        IReadOnlyList<FirmwareInspectionSnapshotResult> results, IReadOnlyDictionary<string, string> paths)
    {
        ActiveSessionSnapshot executable = AdoptCtrlRamBatch(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), results);
        Assert.True(executable.ExecutionAdmitted);
        Assert.NotNull(await _host.Services.CtrlRamAuthoring.GetActionReadinessAsync(
            "NT51929", "single", paths, executable, TestContext.Current.CancellationToken));
    }

    private static void AssertCtrlRamRepairHealth(AuthoringInputSlotStatus status, byte[] source, int copiedLength)
    {
        bool truncated = source.Length > copiedLength;
        Assert.Equal(truncated ? AuthoringSlotLifecycle.Warning : AuthoringSlotLifecycle.Verified, status.InspectionLifecycle);
        Assert.Equal(truncated ? "CTRLRAM_SIZE_WARNING" : InputArtifactInspectionIssueCodes.Ready, status.InspectionIssueCode);
        Assert.False(status.BlocksBuild);
        Assert.Equal(FileStamp.FromBytes(source), status.FileStamp);
        CompiledInputArtifactInspectionResult inspection = Assert.IsType<CompiledInputArtifactInspectionResult>(status.Inspection);
        Assert.Equal(source.Length, inspection.ActualLength);
        Assert.Equal(copiedLength, inspection.RequiredEndExclusive);
        Assert.Equal(new ByteRange(0, copiedLength), inspection.AcceptedSnapshotRange);
        ByteRange? expectedTrailing = truncated ? new ByteRange(copiedLength, source.Length - copiedLength) : null;
        Assert.Equal(expectedTrailing, inspection.IgnoredTrailingRange);
        Assert.Equal(truncated ? CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes : CompiledInputArtifactInspectionNextAction.None,
            status.InspectionNextAction);
        GoldenAssert.AssertEqualsGolden(source, Assert.IsType<ReadOnlyMemory<byte>>(status.AcceptedBytes).ToArray());
    }

    private void AssertCtrlRamInspectionNamingRefused(ResolvedCapability capability, ActiveSessionSnapshot session,
        byte[] reference, byte[] nf)
    {
        FirmwareArtifactPayload[] artifacts =
        [
            new(CompositionAddressSpaceIds.ReferenceBase, reference),
            new("replace-ctrlram-nf", nf),
        ];
        MetadataInspectionSnapshot metadata = FirmwareMetadataInspector.Inspect(
            new MetadataInspectionRequest(capability.MetadataPlan, 1, artifacts));
        _ = Assert.Throws<ArgumentException>(() => OutputNamingAdmissionIdentity.Capture(capability, 1));
        _ = Assert.Throws<ArgumentException>(() => AcceptedOutputNamingInspection.Accept(capability, metadata, 1, artifacts));
        _ = Assert.Throws<InvalidOperationException>(() => AcceptedSessionOutputNameResolver.Resolve(session, capability, DateTimeOffset.UnixEpoch));
        _ = Assert.Throws<InvalidOperationException>(() => _host.Services.CompositionOutputNaming.ResolveAcceptedOutput(session));
    }

    private static ResolvedCapability CtrlRamBatchCapability(IReadOnlyList<FirmwareInspectionSnapshotResult> results)
    {
        AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(results[0].Inspection.InputSlotCatalog);
        return Assert.IsType<ResolvedCapability>(Assert.Single(catalog.Routes).ExactCapability);
    }

    private ActiveSessionSnapshot AdoptCtrlRamBatch(AuthoringSessionState state, IReadOnlyList<FirmwareInspectionSnapshotResult> results)
    {
        AuthoringSessionTransitionResult adopted = _host.Services.CtrlRamAuthoring.AdoptInspectedBatch(
            state, results[0].Inspection.InputSlotCatalog!,
            [.. results.Select(result => Assert.IsType<AuthoringInputSlotStatus>(result.Inspection.InputSlotStatus))],
            results[0].Inspection.CtrlRamBaseInspection);
        Assert.True(adopted.Succeeded, adopted.Issue?.Message);
        return Assert.IsType<ActiveSessionSnapshot>(adopted.Snapshot);
    }

    private static Dictionary<string, string> CtrlRamRepairPaths(TempWorkspace? selected = null)
    {
        return new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = CtrlRamRepairPath(selected, "base.bin"),
            ["replace-ctrlram-nf"] = CtrlRamRepairPath(selected, "nf.bin"),
        };
    }

    private static FirmwareInspectionSnapshotInput[] CtrlRamRepairInputs(TempWorkspace? selected = null)
    {
        return [.. CtrlRamInspectionInputs(includeNormal: false)
            .Select(input => input with { Path = CtrlRamRepairPath(selected, input.Path) })];
    }

    private static string CtrlRamRepairPath(TempWorkspace? selected, string fileName)
    {
        return selected?.PathFor(fileName) ?? Path.GetFullPath(fileName);
    }

    private ActiveSessionSnapshot PrepareCtrlRamRepair(
        Dictionary<string, string> paths, Dictionary<string, byte[]> bytes, AuthoringSessionState? state = null)
    {
        CtrlRamAuthoringSessionPreparation preparation = _host.Services.CtrlRamAuthoring.PrepareSession(
            state ?? new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes);
        Assert.True(preparation.Succeeded, CompositionExecutionTestSupport.FormatIssues(preparation.Issues));
        return Assert.IsType<ActiveSessionSnapshot>(preparation.AcceptedSession);
    }

    private static void AssertCtrlRamExecutableMatches(
        ResolvedCapability expected, ResolvedCapability actual, bool ab, int copiedLength)
    {
        Assert.True(actual.ExecutionAdmitted);
        Assert.True(CompiledAuthoringWorkflowService.IsEquivalentExactCapability(expected, actual));
        Assert.Equal(expected.Identity, actual.Identity);
        Assert.Equal(expected.CapabilityFingerprint, actual.CapabilityFingerprint);
        Assert.Equal(expected.ResolutionToken, actual.ResolutionToken);
        Assert.Equal(expected.CompiledComposition.Eligibility, actual.CompiledComposition.Eligibility);
        Assert.Equal(expected.CompiledComposition.CompilationFingerprint, actual.CompiledComposition.CompilationFingerprint);
        (string? Source, ByteRange? SourceRange, string Target, ByteRange TargetRange)[] expectedCopies = ab
            ? [("replace-ctrlram-nf", new ByteRange(0, copiedLength), "ab-replace/a-bank/work", new ByteRange(0x1FC00, copiedLength)),
               ("replace-ctrlram-nf", new ByteRange(0, copiedLength), "ab-replace/b-bank/work", new ByteRange(0x1FC00, copiedLength))]
            : [("replace-ctrlram-nf", new ByteRange(0, copiedLength), "output-image", new ByteRange(0x1FC00, copiedLength))];
        Assert.Equal(expectedCopies, CtrlRamNfCopies(actual));
        Assert.Equal(CtrlRamNfCopies(expected), CtrlRamNfCopies(actual));
    }

    private static (string? Source, ByteRange? SourceRange, string Target, ByteRange TargetRange)[] CtrlRamNfCopies(ResolvedCapability capability)
    {
        return [.. capability.CompiledComposition.Plan.OrderedOperations
            .Where(static operation => operation.SourceSpaceId == "replace-ctrlram-nf")
            .Select(static operation => (operation.SourceSpaceId, operation.SourceRange, operation.TargetSpaceId, operation.TargetRange))];
    }

    private async Task AssertCtrlRamRepairBuildsAsync(
        ActiveSessionSnapshot adopted, ActiveSessionSnapshot prepared, ActiveSessionSnapshot clean,
        byte[] reference, byte[] nf, bool ab, int copiedLength)
    {
        using var workspace = TempWorkspace.Create("ctrlram-repaired-source");
        CanonicalFormalRuntimePassThroughProcessor processor = new();
        CompositionRunResult adoptedBuild = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            _host.Canonical, adopted, true, workspace.PathFor("adopted.bin"), processor, TestContext.Current.CancellationToken);
        CompositionRunResult repairedBuild = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            _host.Canonical, prepared, true, workspace.PathFor("repaired.bin"), processor, TestContext.Current.CancellationToken);
        CompositionRunResult cleanBuild = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            _host.Canonical, clean, true, workspace.PathFor("clean.bin"), processor, TestContext.Current.CancellationToken);
        byte[] expected = (byte[])reference.Clone();
        nf.AsSpan(0, copiedLength).CopyTo(expected.AsSpan(0x1FC00));
        if (ab)
        {
            nf.AsSpan(0, copiedLength).CopyTo(expected.AsSpan(0x40000 + 0x1FC00));
        }
        Assert.True(adoptedBuild.Succeeded, CompositionExecutionTestSupport.FormatIssues(adoptedBuild.Report.Issues));
        Assert.True(repairedBuild.Succeeded, CompositionExecutionTestSupport.FormatIssues(repairedBuild.Report.Issues));
        Assert.True(cleanBuild.Succeeded, CompositionExecutionTestSupport.FormatIssues(cleanBuild.Report.Issues));
        Assert.NotNull(adoptedBuild.CommittedOutputId);
        Assert.NotNull(repairedBuild.CommittedOutputId);
        Assert.NotNull(cleanBuild.CommittedOutputId);
        GoldenAssert.AssertEqualsGolden(expected, adoptedBuild.OutputBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(expected, repairedBuild.OutputBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(expected, cleanBuild.OutputBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(cleanBuild.OutputBytes.ToArray(), repairedBuild.OutputBytes.ToArray());
    }

    private static CapabilityActionReadinessSnapshot CtrlRamReadyDependencies(ResolvedCapability capability, AuthoringRevision revision)
    {
        RuntimeDependencyReadinessRequest request = RuntimeDependencyReadinessRequest.FromResolvedCapability(capability, revision);
        RuntimeDependencyReadinessSnapshot runtime = new(request.RouteId, request.CapabilityFingerprint,
            request.CompilationFingerprint, request.ResolutionToken, request.AuthoringRevision, 1, DateTimeOffset.UnixEpoch,
            request.Dependencies.Select(static dependency => RuntimeDependencyEntry.Ready(dependency.ProcessorId, dependency.ToolBindingId)));
        return CapabilityActionReadinessResolver.Resolve(CapabilityAdmissionSnapshot.FromResolvedCapability(capability, revision),
            [new CapabilityChildReadiness(CompositionAddressSpaceIds.ReferenceBase, ResolvedChildReadiness.Ready),
             new CapabilityChildReadiness("replace-ctrlram-nf", ResolvedChildReadiness.Ready)], runtime, 1);
    }
}
