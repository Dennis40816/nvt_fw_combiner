using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class FirmwareInspectionSnapshotTests
{
    /// <summary>A reportful CtrlRAM reference resolves one bounded read-only DPCMI display plan.</summary>
    [Fact]
    public async Task Nt51926ReportfulCtrlRamReferenceUsesOneBoundedDpcmiQuery()
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51926-fw200-single-auto-prj-597-20260718");
        JsonElement[] artifacts = [.. fixtureCase.GetProperty("artifacts").EnumerateArray()];
        string basePath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "expected-output"));
        string normalPath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "normal-ctrlram-input"));
        var calls = new List<(
            string IcId,
            string WorkflowId,
            string IcCountVariant,
            long? Capacity)>();
        ICanonicalCapabilityQuery queryCatalog = BootstrapTestHost.Canonical.Catalog;
        BuiltInFirmwareInspection firmwareInspection = CreateInspection(
            new InterceptingMetadataPlanQuery(
                queryCatalog,
                (icId, workflowId, icCountVariant, outputCapacity) =>
                {
                    calls.Add((icId, workflowId, icCountVariant, outputCapacity));
                    return queryCatalog.ResolveFullImageMetadataPlan(icId, outputCapacity!.Value);
                }),
            new DelegatingContentInspector(static (path, _, _) =>
            {
                byte[] bytes = File.ReadAllBytes(path);
                return ValueTask.FromResult(new SelectedFileContentInspection(
                    FileStamp.FromBytes(bytes),
                    Path.GetFileName(path),
                    acceptedBytes: bytes));
            }));

        FirmwareInspectionBatchResult batch = await firmwareInspection.InspectFirmwareBatchAsync(
            "NT51926",
            [
                new FirmwareInspectionSnapshotInput(
                    "base",
                    basePath,
                    CtrlRamRequest: new CtrlRamInspectionRequest(
                        IcNumberSelectionTokens.SingleChip),
                    CtrlRamReplaceAddressSpaceId:
                        CompositionAddressSpaceIds.ReferenceBase),
                new FirmwareInspectionSnapshotInput(
                    "normal",
                    normalPath,
                    CtrlRamReplaceAddressSpaceId: "replace-ctrlram-normal"),
            ],
            TestContext.Current.CancellationToken);

        FirmwareInspectionSnapshot baseInspection = batch.InspectionsById["base"];
        AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<
            AuthoringCapabilityCatalogSnapshot>(baseInspection.InputSlotCatalog);
        ResolvedCapability exact = Assert.IsType<ResolvedCapability>(
            Assert.Single(catalog.Routes).ExactCapability);
        Assert.DoesNotContain(exact.MetadataPlan.Entries, entry =>
            StringComparer.Ordinal.Equals(
                entry.Definition.StructureDefinition.Definition.DefinitionId,
                DpcmiMetadataContract.StructureId));
        Assert.NotEmpty(exact.MetadataPlan.Definition.ReportProjections);
        Assert.Equal(
            [("NT51926", "full-image", "none", 0x40000L)],
            calls);
        Assert.Equal(
            "0200",
            Assert.IsType<DpVersionMetadata>(baseInspection.DpVersion).VersionToken);
        Assert.Equal(
            (ushort)597,
            Assert.IsType<CmiDpCodeMetadata>(baseInspection.CmiDpCode).JiraNumber);
        Assert.Null(baseInspection.DpMetadataPrerequisite);
    }

    /// <summary>An exact reportless CtrlRAM plan does not suppress independent read-only Base DP facts.</summary>
    [Fact]
    public async Task Nt51950ReportlessCtrlRamReferenceUsesOneBoundedDpcmiQuery()
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51950-fw200-single-auto-prj-676-20260717");
        JsonElement[] artifacts = [.. fixtureCase.GetProperty("artifacts").EnumerateArray()];
        string basePath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "expected-output"));
        string nfPath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "postbuild-nf-ctrlram"));
        var calls = new List<(string IcId, string WorkflowId, string IcCountVariant, long? Capacity)>();
        ICanonicalCapabilityQuery queryCatalog = BootstrapTestHost.Canonical.Catalog;
        BuiltInFirmwareInspection firmwareInspection = CreateInspection(
            new InterceptingMetadataPlanQuery(
                queryCatalog,
                (icId, workflowId, icCountVariant, outputCapacity) =>
                {
                    calls.Add((icId, workflowId, icCountVariant, outputCapacity));
                    return queryCatalog.ResolveFullImageMetadataPlan(icId, outputCapacity!.Value);
                }),
            new DelegatingContentInspector(static (path, _, _) =>
            {
                byte[] bytes = File.ReadAllBytes(path);
                return ValueTask.FromResult(new SelectedFileContentInspection(
                    FileStamp.FromBytes(bytes),
                    Path.GetFileName(path),
                    acceptedBytes: bytes));
            }));

        FirmwareInspectionBatchResult batch = await firmwareInspection.InspectFirmwareBatchAsync(
            "NT51950",
            [
                new FirmwareInspectionSnapshotInput(
                    "base",
                    basePath,
                    CtrlRamRequest: new CtrlRamInspectionRequest(
                        IcNumberSelectionTokens.SingleChip),
                    CtrlRamReplaceAddressSpaceId:
                        CompositionAddressSpaceIds.ReferenceBase),
                new FirmwareInspectionSnapshotInput(
                    "nf",
                    nfPath,
                    CtrlRamReplaceAddressSpaceId: "replace-ctrlram-nf"),
            ],
            TestContext.Current.CancellationToken);

        FirmwareInspectionSnapshot inspection = batch.InspectionsById["base"];
        AuthoringCapabilityCatalogSnapshot catalog =
            Assert.IsType<AuthoringCapabilityCatalogSnapshot>(inspection.InputSlotCatalog);
        ResolvedCapability exact = Assert.IsType<ResolvedCapability>(
            Assert.Single(catalog.Routes).ExactCapability);
        Assert.Empty(exact.MetadataPlan.Entries);
        Assert.Empty(exact.MetadataPlan.Definition.ReportProjections);
        Assert.Equal([("NT51950", "full-image", "none", 0x40000L)], calls);
        Assert.NotNull(inspection.InputSlotStatus);
        Assert.Equal("D86-00", Assert.IsType<DpVersionMetadata>(inspection.DpVersion).DisplayValue);
        Assert.Equal("8600", Assert.IsType<CmiDpCodeMetadata>(inspection.CmiDpCode).VersionToken);
        Assert.Null(inspection.DpMetadataPrerequisite);
        Assert.Equal(FileStamp.FromBytes(File.ReadAllBytes(basePath)), inspection.FileStamp);
        Assert.Null(batch.InspectionsById["nf"].DpVersion);
        Assert.Null(batch.InspectionsById["nf"].CmiDpCode);
    }

    /// <summary>NT51923 adopts each bounded inspection once and retains one exact route instance.</summary>
    [Fact]
    public async Task Nt51923CtrlRamAdoptionReusesInspectedBytesAndEquivalentCapability()
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51923-fw141-single-auto-prj-662-20260717");
        JsonElement[] artifacts = [.. fixtureCase.GetProperty("artifacts").EnumerateArray()];
        string basePath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "expected-output"));
        string normalPath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "postbuild-normal-ctrlram"));
        using var workspace = TempWorkspace.Create("nfc-ctrlram-adoption-path-change");
        string secondBasePath = workspace.Write("base-b.bin", File.ReadAllBytes(basePath));
        string secondNormalPath = workspace.Write("normal-b.bin", File.ReadAllBytes(normalPath));
        var metadataCalls = new List<(
            string IcId,
            string WorkflowId,
            string IcCountVariant,
            long? Capacity)>();
        ICanonicalCapabilityQuery queryCatalog = BootstrapTestHost.Canonical.Catalog;
        BuiltInFirmwareInspection inspection = CreateInspection(
            new InterceptingMetadataPlanQuery(
                queryCatalog,
                (icId, workflowId, icCountVariant, outputCapacity) =>
                {
                    metadataCalls.Add((
                        icId,
                        workflowId,
                        icCountVariant,
                        outputCapacity));
                    return queryCatalog.ResolveFullImageMetadataPlan(icId, outputCapacity!.Value);
                }),
            new DelegatingContentInspector(static (path, _, _) =>
            {
                byte[] bytes = File.ReadAllBytes(path);
                return ValueTask.FromResult(new SelectedFileContentInspection(
                    FileStamp.FromBytes(bytes),
                    Path.GetFileName(path),
                    acceptedBytes: bytes));
            }));
        ICtrlRamAuthoring authoring = BootstrapTestHost.Services.CtrlRamAuthoring;
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);

        async Task<(AuthoringCapabilityCatalogSnapshot Catalog,
            AuthoringInputSlotStatus[] Statuses)> InspectAsync(
                long revision,
                string selectedBasePath,
                string selectedNormalPath)
        {
            FirmwareInspectionBatchResult batch = await inspection.InspectFirmwareBatchAsync(
                "NT51923",
                [
                    new FirmwareInspectionSnapshotInput(
                        "base",
                        selectedBasePath,
                        CtrlRamRequest: new CtrlRamInspectionRequest(
                            IcNumberSelectionTokens.SingleChip),
                        AuthoringRevision: revision,
                        CtrlRamReplaceAddressSpaceId:
                            CompositionAddressSpaceIds.ReferenceBase),
                    new FirmwareInspectionSnapshotInput(
                        "normal",
                        selectedNormalPath,
                        AuthoringRevision: revision,
                        CtrlRamReplaceAddressSpaceId: "replace-ctrlram-normal"),
                ],
                TestContext.Current.CancellationToken);
            FirmwareInspectionSnapshot[] snapshots = [.. batch.InspectionsById.Values];
            FirmwareInspectionSnapshot baseInspection = batch.InspectionsById["base"];
            AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<
                AuthoringCapabilityCatalogSnapshot>(baseInspection.InputSlotCatalog);
            ResolvedCapability exact = Assert.IsType<ResolvedCapability>(
                Assert.Single(catalog.Routes).ExactCapability);
            Assert.NotEmpty(exact.MetadataPlan.Entries);
            Assert.DoesNotContain(exact.MetadataPlan.Entries, entry =>
                StringComparer.Ordinal.Equals(
                    entry.Definition.StructureDefinition.Definition.DefinitionId,
                    DpcmiMetadataContract.StructureId));
            _ = Assert.IsType<DpVersionMetadata>(baseInspection.DpVersion);
            _ = Assert.IsType<CmiDpCodeMetadata>(baseInspection.CmiDpCode);
            Assert.Null(baseInspection.DpMetadataPrerequisite);
            AuthoringInputSlotStatus baseStatus = Assert.IsType<AuthoringInputSlotStatus>(baseInspection.InputSlotStatus);
            Assert.Same(baseInspection.StandardTpSvn, Assert.Single(baseStatus.TpSvnObservations).Observation);
            Assert.Equal([new AuthoringTpSvnObservation(null, baseInspection.StandardTpSvn!)], baseStatus.TpSvnObservations);
            return (
                catalog,
                [.. snapshots.Select(snapshot => Assert.IsType<AuthoringInputSlotStatus>(
                    snapshot.InputSlotStatus))]);
        }

        (AuthoringCapabilityCatalogSnapshot firstCatalog,
            AuthoringInputSlotStatus[] firstStatuses) = await InspectAsync(
                1,
                basePath,
                normalPath);
        AuthoringSessionTransitionResult first = authoring.AdoptInspectedBatch(
            session,
            firstCatalog,
            firstStatuses);
        Assert.True(first.Succeeded, first.Issue?.Message);
        ActiveSessionSnapshot firstSnapshot = first.Snapshot!;
        Assert.Equal(new AuthoringRevision(2), firstSnapshot.AuthoringRevision);
        Assert.All(firstStatuses, status => Assert.Same(
            status.AcceptedByteArray,
            firstSnapshot.InputSlotStatuses.Single(adopted =>
                adopted.SlotId == status.SlotId).AcceptedByteArray));
        AuthoringTpSvnObservation firstObservation = Assert.Single(firstStatuses.SelectMany(static status => status.TpSvnObservations));
        Assert.Same(firstObservation, Assert.Single(firstSnapshot.InputSlotStatuses.SelectMany(static status => status.TpSvnObservations)));
        CompositionIssueSnapshotIdentity firstIdentity = new(firstSnapshot.WorkflowId, firstSnapshot.SelectedRouteId,
            firstSnapshot.AuthoringRevision, firstSnapshot.ResolutionToken, CompositionIssueStage.Authoring);
        Assert.Same(firstObservation.Observation, Assert.Single(CompositionIssueSnapshotProjector.CreateTpSvnInputs(firstSnapshot, firstIdentity)).Observation);

        (AuthoringCapabilityCatalogSnapshot secondCatalog,
            AuthoringInputSlotStatus[] secondStatuses) = await InspectAsync(
                firstSnapshot.AuthoringRevision.Value,
                secondBasePath,
                secondNormalPath);
        AuthoringSessionTransitionResult second = authoring.AdoptInspectedBatch(
            session,
            secondCatalog,
            secondStatuses);
        Assert.True(second.Succeeded, second.Issue?.Message);
        ActiveSessionSnapshot secondSnapshot = second.Snapshot!;
        Assert.Equal(new AuthoringRevision(3), secondSnapshot.AuthoringRevision);
        Assert.Same(firstSnapshot.ExactCapability, secondSnapshot.ExactCapability);
        Assert.Equal(
            [secondBasePath, secondNormalPath],
            secondSnapshot.Slots.Select(static slot => slot.SelectedPath).Order(StringComparer.Ordinal));
        Assert.All(secondStatuses, status => Assert.Same(
            status.AcceptedByteArray,
            secondSnapshot.InputSlotStatuses.Single(adopted =>
                adopted.SlotId == status.SlotId).AcceptedByteArray));
        Assert.Same(Assert.Single(secondStatuses.SelectMany(static status => status.TpSvnObservations)),
            Assert.Single(secondSnapshot.InputSlotStatuses.SelectMany(static status => status.TpSvnObservations)));
        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(secondSnapshot, firstIdentity));

        (AuthoringCapabilityCatalogSnapshot concurrentSecondCatalog,
            AuthoringInputSlotStatus[] concurrentSecondStatuses) = await InspectAsync(
                1,
                secondBasePath,
                secondNormalPath);
        var concurrentSession = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        AuthoringSessionTransitionResult[] concurrent = await Task.WhenAll(
            Task.Run(() => authoring.AdoptInspectedBatch(
                concurrentSession,
                firstCatalog,
                firstStatuses),
                TestContext.Current.CancellationToken),
            Task.Run(() => authoring.AdoptInspectedBatch(
                concurrentSession,
                concurrentSecondCatalog,
                concurrentSecondStatuses),
                TestContext.Current.CancellationToken));
        _ = Assert.Single(concurrent, static result => result.Succeeded);
        AuthoringSessionTransitionResult stale = Assert.Single(
            concurrent,
            static result => !result.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, stale.Issue!.Code);
        string[] finalPaths =
        [
            .. concurrentSession.CurrentSnapshot!.Slots
                .Select(static slot => slot.SelectedPath!)
                .Order(StringComparer.Ordinal),
        ];
        Assert.True(
            finalPaths.SequenceEqual([basePath, normalPath]) ||
            finalPaths.SequenceEqual([secondBasePath, secondNormalPath]));
        Assert.Equal(
            Enumerable.Repeat(
                ("NT51923", "full-image", "none", (long?)0x40000),
                3),
            metadataCalls);

        var countingAdapter = new CountingCtrlRamAuthoringAdapter(
            new BuiltInCtrlRamAuthoringAdapter(
                CompositionHostServices.CreateBuiltInFirmwareSource(),
                BootstrapTestHost.Canonical.Catalog,
                BootstrapTestHost.Canonical.Projection));
        var countedAuthoring = new CtrlRamAuthoringExperience(
            countingAdapter,
            BootstrapTestHost.Services.ExternalEnvironment,
            new FirmwareArtifactClassificationResolver(BootstrapTestHost.Canonical.Catalog, BootstrapTestHost.Services.Compiler));
        FirmwareInspectionStatusBatch countedBatch = countedAuthoring.InspectInputSlots(
            "NT51923",
            [
                new FirmwareInspectionSnapshotInput(
                    "base",
                    basePath,
                    CtrlRamRequest: new CtrlRamInspectionRequest(
                        IcNumberSelectionTokens.SingleChip),
                    AuthoringRevision: 1,
                    CtrlRamReplaceAddressSpaceId:
                        CompositionAddressSpaceIds.ReferenceBase),
                new FirmwareInspectionSnapshotInput(
                    "normal",
                    normalPath,
                    AuthoringRevision: 1,
                    CtrlRamReplaceAddressSpaceId: "replace-ctrlram-normal"),
            ],
            static path => File.ReadAllBytes(path));
        Assert.Equal(1, countingAdapter.ResolveCalls);
        (int Resolve, int IsAccepted) callsAfterInspection = countingAdapter.Counts;
        AuthoringSessionTransitionResult countedAdoption = countedAuthoring.AdoptInspectedBatch(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace),
            Assert.IsType<AuthoringCapabilityCatalogSnapshot>(countedBatch.Catalog),
            [.. countedBatch.Statuses.Values]);
        Assert.True(countedAdoption.Succeeded, countedAdoption.Issue?.Message);
        Assert.Equal(callsAfterInspection, countingAdapter.Counts);
    }

    /// <summary>Prepare cannot adopt a compilation from a publication different from its base observations.</summary>
    [Fact]
    public void CtrlRamPrepareRefusesPublicationChangedBetweenClassificationAndCompilation()
    {
        var host = new IsolatedBootstrapTestHost();
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        var adapter = new CountingCtrlRamAuthoringAdapter(new BuiltInCtrlRamAuthoringAdapter(CompositionHostServices.CreateBuiltInFirmwareSource(), host.Canonical.Catalog, host.Canonical.Projection));
        var owner = new CtrlRamAuthoringExperience(adapter, host.Services.ExternalEnvironment,
            new FirmwareArtifactClassificationResolver(host.Canonical.Catalog, host.Services.Compiler));
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        Assert.True(owner.PrepareSession(new(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes).Succeeded);
        adapter.BeforeResolve = () => Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation refused = owner.PrepareSession(state, "NT51929", "single", paths, bytes);
        Assert.False(refused.Succeeded);
        Assert.Contains(refused.Issues, static issue => issue.Code == AuthoringSessionIssueCodes.StaleInspection);
        Assert.Null(state.CurrentSnapshot);
    }

    /// <summary>An inspection whose catalog reloads before compilation keeps its slot status and attaches no TP SVN of the old publication.</summary>
    [Fact]
    public void CtrlRamInspectionDropsTpSvnWhenThePublicationChangesBeforeCompilation()
    {
        var host = new IsolatedBootstrapTestHost();
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        var adapter = new CountingCtrlRamAuthoringAdapter(new BuiltInCtrlRamAuthoringAdapter(CompositionHostServices.CreateBuiltInFirmwareSource(), host.Canonical.Catalog, host.Canonical.Projection));
        var owner = new CtrlRamAuthoringExperience(adapter, host.Services.ExternalEnvironment,
            new FirmwareArtifactClassificationResolver(host.Canonical.Catalog, host.Services.Compiler));
        (_, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        FirmwareInspectionSnapshotInput[] inputs =
        [
            new("base", CompositionSlotIds.ReplaceBase + ".bin", CtrlRamRequest: new("single"),
                CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
            new("nf", "replace-ctrlram-nf.bin", CtrlRamReplaceAddressSpaceId: "replace-ctrlram-nf"),
        ];
        FirmwareInspectionStatusBatch current = owner.InspectInputSlots("NT51929", inputs, path => bytes[Path.GetFileNameWithoutExtension(path)]);
        Assert.Equal(["a-bank", "b-bank"], current.Statuses["base"].TpSvnObservations.Select(static entry => entry.RegionId));
        adapter.BeforeResolve = () => Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        FirmwareInspectionStatusBatch changed = owner.InspectInputSlots("NT51929", inputs, path => bytes[Path.GetFileNameWithoutExtension(path)]);

        AuthoringInputSlotStatus reference = changed.Statuses["base"];
        Assert.NotEqual(changed.CtrlRamBaseInspection!.ResolutionToken, reference.ResolutionToken);
        Assert.Empty(reference.TpSvnObservations);
        Assert.Equal(current.Statuses["base"].InspectionLifecycle, reference.InspectionLifecycle);
        Assert.Equal(current.Statuses["base"].FileStamp, reference.FileStamp);
    }

    /// <summary>PrepareSession refuses an inspection capability even when an adapter returns it beside readable repaired bytes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CtrlRamPrepareRefusesInspectionOnlyAdapterCompilation(bool ab)
    {
        IsolatedBootstrapTestHost host = new();
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        BuiltInCtrlRamAuthoringAdapter inner = new(CompositionHostServices.CreateBuiltInFirmwareSource(), host.Canonical.Catalog, host.Canonical.Projection);
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = ab
            ? bytes[CompositionSlotIds.ReplaceBase]
            : bytes[CompositionSlotIds.ReplaceBase][..0x40000];
        CtrlRamAuthoringDraftState? draft = ab ? new AbCtrlRamDraftState() : null;
        CtrlRamAuthoringCompilation inspection = inner.ResolveForInspection("NT51929", "single", paths, draft,
            new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = bytes[CompositionSlotIds.ReplaceBase],
            });
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(inspection.Capability);
        Assert.Equal(CompiledCompositionEligibility.InputInspectionOnly, capability.CompiledComposition.Eligibility);
        bytes["replace-ctrlram-nf"] = new byte[0x1F90];
        CountingCtrlRamAuthoringAdapter adapter = new(inner) { CompilationOverride = inspection };
        CtrlRamAuthoringExperience owner = new(adapter, host.Services.ExternalEnvironment,
            new FirmwareArtifactClassificationResolver(host.Canonical.Catalog, host.Services.Compiler));
        AuthoringSessionState state = new(ExperienceIds.CtrlRamReplace);

        CtrlRamAuthoringSessionPreparation refused = owner.PrepareSession(state, "NT51929", "single", paths, bytes, draft);

        Assert.False(refused.Succeeded);
        Assert.Null(refused.AcceptedSession);
        Assert.Null(state.CurrentSnapshot);
        Assert.Equal(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted, Assert.Single(refused.Issues).Code);
    }

    /// <summary>Readiness of the accepted request compiles nothing; a differently written or different request and a catalog reload compile.</summary>
    [Fact]
    public async Task CtrlRamReadinessReadsTheAcceptedSessionWithoutCompiling()
    {
        var host = new IsolatedBootstrapTestHost();
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        var adapter = new CountingCtrlRamAuthoringAdapter(new BuiltInCtrlRamAuthoringAdapter(CompositionHostServices.CreateBuiltInFirmwareSource(), host.Canonical.Catalog, host.Canonical.Projection));
        var owner = new CtrlRamAuthoringExperience(adapter, host.Services.ExternalEnvironment,
            new FirmwareArtifactClassificationResolver(host.Canonical.Catalog, host.Services.Compiler));
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        CtrlRamAuthoringSessionPreparation prepared = owner.PrepareSession(new(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes);
        Assert.True(prepared.Succeeded);
        (int Resolve, int IsAccepted) callsAfterPrepare = adapter.Counts;
        ValueTask<CapabilityActionReadinessSnapshot?> Readiness(string icId, string number, Dictionary<string, string> selected)
        {
            return owner.GetActionReadinessAsync(icId, number, selected, prepared.AcceptedSession!, TestContext.Current.CancellationToken);
        }
        Dictionary<string, string> With(string slotId, string path)
        {
            return new(paths, StringComparer.Ordinal) { [slotId] = path };
        }

        Assert.NotNull(await Readiness("NT51929", "single", paths));
        Assert.Equal(callsAfterPrepare, adapter.Counts);
        (int resolvedBefore, int comparedBefore) = adapter.Counts;
        Assert.Null(await Readiness("NT51929", "SINGLE", paths));
        Assert.Null(await Readiness("nt51929", "single", paths));
        Assert.Null(await Readiness("NT51929", "2", paths));
        Assert.Null(await Readiness("NT51950", "single", paths));
        Assert.Null(await Readiness("NT51929", "single", With("replace-ctrlram-nf", paths[CompositionSlotIds.ReplaceBase])));
        Assert.Null(await Readiness("NT51929", "single", With("replace-ctrlram-other", paths["replace-ctrlram-nf"])));
        Assert.Equal((resolvedBefore, comparedBefore + 6), adapter.Counts);
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        Assert.NotNull(await Readiness("NT51929", "single", paths));
        Assert.Equal((resolvedBefore, comparedBefore + 7), adapter.Counts);
    }

    private sealed class CountingCtrlRamAuthoringAdapter(ICtrlRamAuthoringAdapter inner)
        : ICtrlRamAuthoringAdapter
    {
        internal int ResolveCalls { get; private set; }
        internal Action? BeforeResolve { get; set; }
        internal CtrlRamAuthoringCompilation? CompilationOverride { get; set; }

        internal (int Resolve, int IsAccepted) Counts =>
            (ResolveCalls, IsAcceptedCapabilityCalls);

        private int IsAcceptedCapabilityCalls { get; set; }

        public CapabilityRouteResolutionResult ResolveAbReferenceRoute(string icId, string number)
        {
            return inner.ResolveAbReferenceRoute(icId, number);
        }

        public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
        {
            return inner.ValidateAbReference(layout, reference);
        }

        public CtrlRamInspectionDisplay GetDiscoveryDisplay(
            string icId,
            string number)
        {
            return inner.GetDiscoveryDisplay(icId, number);
        }

        public CtrlRamInspectionDisplay GetDiscoveryDisplayFromAcceptedBase(
            string icId,
            string number,
            ReadOnlyMemory<byte> acceptedBaseBytes)
        {
            return inner.GetDiscoveryDisplayFromAcceptedBase(icId, number, acceptedBaseBytes);
        }

        public CtrlRamAuthoringCompilation Resolve(
            string icId,
            string number,
            IReadOnlyDictionary<string, string> slotPaths,
            CtrlRamAuthoringDraftState? firmwareVersionEdit,
            IReadOnlyDictionary<string, byte[]>? selectedInputBytes = null)
        {
            ResolveCalls++;
            BeforeResolve?.Invoke();
            return CompilationOverride ?? inner.Resolve(
                icId,
                number,
                slotPaths,
                firmwareVersionEdit,
                selectedInputBytes);
        }

        public CtrlRamAuthoringCompilation ResolveForInspection(
            string icId,
            string number,
            IReadOnlyDictionary<string, string> slotPaths,
            CtrlRamAuthoringDraftState? firmwareVersionEdit,
            IReadOnlyDictionary<string, byte[]> selectedInputBytes)
        {
            ResolveCalls++;
            BeforeResolve?.Invoke();
            return inner.ResolveForInspection(icId, number, slotPaths, firmwareVersionEdit, selectedInputBytes);
        }

        public bool IsAcceptedCapability(
            string icId,
            string number,
            IReadOnlyDictionary<string, string> slotPaths,
            CtrlRamAuthoringDraftState? firmwareVersionEdit,
            IReadOnlyDictionary<string, byte[]>? selectedInputBytes,
            ResolvedCapability capability,
            out IReadOnlyDictionary<string, string> expectedPaths,
            out IReadOnlyList<CompositionIssue> issues)
        {
            IsAcceptedCapabilityCalls++;
            return inner.IsAcceptedCapability(
                icId,
                number,
                slotPaths,
                firmwareVersionEdit,
                selectedInputBytes,
                capability,
                out expectedPaths,
                out issues);
        }
    }
}
