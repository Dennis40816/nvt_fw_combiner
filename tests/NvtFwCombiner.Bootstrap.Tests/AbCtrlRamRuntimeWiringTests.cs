using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Candidate catalog admission and the real Application Preview/Build boundary.</summary>
public sealed class AbCtrlRamRuntimeWiringTests
{
    /// <summary>A damaged OSD A or B Backup remains recognized as AB and reports its bank issue.</summary>
    [Theory]
    [InlineData(0, "version-bar", "input.bank-reference.version-bar")]
    [InlineData(0, "zero-count", "input.bank-reference.count-zero")]
    [InlineData(0, "different-count", "input.bank-reference.count")]
    [InlineData(0, "moved-marker", "input.bank-reference.metadata-unreadable")]
    [InlineData(0, "missing-marker", "input.bank-reference.metadata-unreadable")]
    [InlineData(0x40000, "version-bar", "input.bank-reference.version-bar")]
    [InlineData(0x40000, "zero-count", "input.bank-reference.count-zero")]
    [InlineData(0x40000, "different-count", "input.bank-reference.count")]
    [InlineData(0x40000, "moved-marker", "input.bank-reference.metadata-unreadable")]
    [InlineData(0x40000, "missing-marker", "input.bank-reference.metadata-unreadable")]
    public void Nt51950OsdDamagedBankRemainsTerminalAb(int bankStart, string damage, string issueCode)
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51950-ab-osd-d03t02-20260924");
        JsonElement artifact = golden.GetProperty("artifacts").EnumerateArray().Single(static item =>
            item.GetProperty("artifactId").GetString() == "expected-output");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
        int backup = bankStart + 0x36000;
        switch (damage)
        {
            case "version-bar": reference[backup + 1] ^= 1; break;
            case "zero-count": reference[backup + 0x17] = 0; break;
            case "different-count": reference[backup + 0x17] = 2; break;
            // NVT-END-FLAG-1113-01: a second marker away from the end flag is ignored, so only a moved marker damages the bank.
            case "moved-marker":
                reference[backup + 0xFFC] ^= 1;
                new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(reference, bankStart + 0x1000);
                break;
            case "missing-marker": reference[backup + 0xFFC] ^= 1; break;
            default: throw new ArgumentOutOfRangeException(nameof(damage));
        }
        if (bankStart == 0x40000)
        {
            Assert.True(BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge("NT51950", 0x40000, selectedInputSlotIds: null,
                out CompiledComposition? standard, out _, out _));
            Assert.Equal(CompiledFirmwareArtifactKind.FlashCode,
                CompiledFirmwareArtifactClassifier.Classify(standard, reference.AsSpan(0, 0x40000)).Kind);
        }
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = reference;
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-950-osd-normal.bin");
        bytes["replace-ctrlram-normal"] = reference.AsSpan(0x25610, 0x5C00).ToArray();
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950",
                [
                    new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                        CtrlRamRequest: new("single", new AbCtrlRamDraftState()),
                        CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
                    new FirmwareInspectionSnapshotInput("normal", "replace-ctrlram-normal.bin",
                        CtrlRamReplaceAddressSpaceId: "replace-ctrlram-normal"),
                ], path => bytes[Path.GetFileNameWithoutExtension(path)]);
        Assert.Equal(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        Assert.Contains(inspected.Issues, issue => issue.Code == issueCode);
        Assert.Null(inspected.Catalog);
        Assert.Empty(inspected.Statuses);
    }

    /// <summary>A wrong execution Number cannot redefine the captured OSD Base as Standard.</summary>
    [Fact]
    public void Nt51950OsdWrongNumberRetainsAbIdentity()
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51950-ab-osd-d03t02-20260924");
        JsonElement artifact = golden.GetProperty("artifacts").EnumerateArray().Single(static item =>
            item.GetProperty("artifactId").GetString() == "expected-output");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950", [new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                    CtrlRamRequest: new("cascade", new AbCtrlRamDraftState()),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => reference);
        Assert.Equal(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        Assert.NotEmpty(inspected.Issues);
        Assert.Null(inspected.Catalog);
    }

    /// <summary>A 1 MiB length without canonical bank evidence never grants AB identity.</summary>
    [Fact]
    public void Nt51950OsdCapacityAloneCannotIdentifyAb()
    {
        byte[] malformed = new byte[0x100000];
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950", [new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                    CtrlRamRequest: new("single", new AbCtrlRamDraftState()),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => malformed);
        Assert.NotEqual(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        Assert.Null(inspected.Catalog);
    }

    /// <summary>A synthetic 1 MiB non-AB image with a real Standard prefix is not a Golden or AB Reference.</summary>
    [Fact]
    public void Nt51950StandardPrefixWithSyntheticTailIsNotAb()
    {
        byte[] standard = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(
            "standard-merge", "NT51950", "expected-output", caseId: "51950-dp-256k"));
        Assert.Equal(0x40000, standard.Length);
        Assert.True(BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge("NT51950", 0x40000, selectedInputSlotIds: null,
            out CompiledComposition? standardPlan, out _, out _));
        Assert.Equal(CompiledFirmwareArtifactKind.FlashCode,
            CompiledFirmwareArtifactClassifier.Classify(standardPlan, standard).Kind);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(standard, out FirmwareConfigMetadata config, out _));
        Assert.True(config.IsFirmwareVersionBarValid);
        byte[] synthetic = [.. Enumerable.Repeat((byte)0xFF, 0x100000)];
        standard.CopyTo(synthetic, 0);
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950", [new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                    CtrlRamRequest: new("single", new AbCtrlRamDraftState()),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => synthetic);
        Assert.NotEqual(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        Assert.Empty(inspected.CtrlRamBaseInspection!.Banks);
    }

    /// <summary>Even two damaged Backups cannot turn a structurally recognized AB Base into executable Standard.</summary>
    [Fact]
    public void Nt51950OsdBothDamagedBanksRemainTerminalAb()
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51950-ab-osd-d03t02-20260924");
        JsonElement artifact = golden.GetProperty("artifacts").EnumerateArray().Single(static item =>
            item.GetProperty("artifactId").GetString() == "expected-output");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
        reference[0x36001] ^= 1;
        reference[0x76001] ^= 1;
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950", [new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                    CtrlRamRequest: new("single", new AbCtrlRamDraftState()),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => reference);
        Assert.Equal(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        Assert.Equal(2, inspected.Issues.Count(static issue => issue.Code == "input.bank-reference.version-bar"));
        Assert.Null(inspected.Catalog);
        Assert.Empty(inspected.Statuses);
    }

    /// <summary>Broken B header relocation with both valid Backups remains terminal AB evidence.</summary>
    [Fact]
    public void Nt51950OsdRelocationDamageRemainsTerminalAb()
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51950-ab-osd-d03t02-20260924");
        JsonElement artifact = golden.GetProperty("artifacts").EnumerateArray().Single(static item =>
            item.GetProperty("artifactId").GetString() == "expected-output");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
        reference[0x4A100] ^= 1;
        foreach (int bankStart in new[] { 0, 0x40000 })
        {
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference.AsSpan(bankStart, 0x40000),
                out FirmwareConfigMetadata config, out _));
            Assert.True(config.IsFirmwareVersionBarValid);
        }
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950", [new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                    CtrlRamRequest: new("single", new AbCtrlRamDraftState()),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => reference);
        Assert.Equal(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        Assert.Contains(inspected.Issues, static issue => issue.Code == "input.bank-reference.invalid");
        Assert.Null(inspected.Catalog);
        Assert.Empty(inspected.Statuses);
    }

    /// <summary>The OSD Base keeps its extra DP tail while each bank selection uses the fixed 512 KiB AB template.</summary>
    [Theory]
    [InlineData(AbCtrlRamBankSelection.A)]
    [InlineData(AbCtrlRamBankSelection.B)]
    [InlineData(AbCtrlRamBankSelection.Both)]
    public async Task Nt51950OsdBaseRetainsTailAndReportsActualEnvelope(AbCtrlRamBankSelection selection)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }

        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51950-ab-osd-d03t02-20260924");
        JsonElement artifact = golden.GetProperty("artifacts").EnumerateArray().Single(static item =>
            item.GetProperty("artifactId").GetString() == "expected-output");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = reference;
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-950-osd-normal.bin");
        bytes["replace-ctrlram-normal"] = reference.AsSpan(0x25610, 0x5C00).ToArray();
        bytes["replace-ctrlram-normal"][0] ^= 0x5A;
        TopologySelection chosen = BootstrapTestHost.Canonical.Compiler.GetAbMergeTopologyChoices("NT51950")
            .Single(static choice => choice.Selection.ChipCount == 1).Selection;
        Assert.True(BootstrapTestHost.Canonical.Compiler.TryCompileAbMergeCapability("NT51950", chosen,
            ["dp-ab-input"], out _, out ResolvedCapability? published, out IReadOnlyList<CompositionIssue> compileIssues),
            string.Join("; ", compileIssues.Select(static issue => issue.Message)));
        (ResolvedCapability? captured, compileIssues) = BootstrapTestHost.Canonical.Compiler.CompilePublishedDynamic(new(
            published!.Identity, ["dp-ab-input"], chosen, MapCapacity: reference.LongLength,
            CapturedArtifacts: [new FirmwareArtifactPayload("dp-ab-input", reference)]));
        Assert.True(captured is not null, string.Join("; ", compileIssues.Select(static issue => issue.Message)));
        FirmwareInspectionStatusBatch inspected =
            ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring).InspectInputSlots(
                "NT51950", [new FirmwareInspectionSnapshotInput("base", CompositionSlotIds.ReplaceBase + ".bin",
                    CtrlRamRequest: new("single", new AbCtrlRamDraftState(selection)),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                path => bytes[Path.GetFileNameWithoutExtension(path)]);
        Assert.Equal(CtrlRamBaseKind.AbFlash, inspected.CtrlRamBaseInspection?.Kind);
        using var workspace = TempWorkspace.Create("ab-950-osd-envelope");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51950", "single", paths, bytes,
            new AbCtrlRamDraftState(selection));
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        ActiveSessionSnapshot session = prepared.AcceptedSession!;
        CompiledComposition composition = session.ExactCapability!.CompiledComposition;
        IcPhysicalMapCompilationContext context =
            Assert.IsType<IcPhysicalMapCompilationContext>(composition.V2Details.Provenance.Context);
        _ = Assert.IsType<IcReferenceBankCompilationContext>(context.BankReference);
        Assert.Equal(0x100000, context.SourceEnvelope?.ActualOutputLength);
        Assert.Equal(0x100000, composition.Plan.OutputInitialization.Capacity);
        if (selection != AbCtrlRamBankSelection.A)
        {
            Assert.Equal(new ByteRange(0, 0x80000), composition.Plan.OrderedOperations.Single(
                static operation => operation.OperationId == "ab-replace/b-finalize").TargetRange);
        }
        Assert.All(composition.Plan.OrderedOperations,
            static operation => Assert.True(operation.TargetRange.EndExclusive <= 0x80000));
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(session.ExactCapability, session, composition);
        Assert.Equal(0x100000, layout.Capacity);
        Assert.Same(context.SourceEnvelope, layout.SourceEnvelope);
        MemoryLayoutSegment tail = Assert.Single(layout.BeforeSegments,
            static segment => segment.Range == new ByteRange(0x80000, 0x80000));
        Assert.Null(tail.CanonicalRegion);
        Assert.Equal(MemoryContentRole.Dp, tail.ContentRole);
        Assert.Equal("reference-base", tail.SourceSlotId);
        MemoryLayoutSectionLocator tailSection = Assert.Single(layout.SectionLocators,
            static section => section.Range == new ByteRange(0x80000, 0x80000));
        Assert.Null(tailSection.Bank);
        Assert.Null(tailSection.CanonicalRegion);
        Assert.Equal(new ByteRange(0, 0x40000), layout.Banks[0].Range);
        Assert.Equal(new ByteRange(0x40000, 0x40000), layout.Banks[1].Range);
        CompositionRunResult built = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, session, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, built.Status);
        GoldenAssert.AssertEqualsGolden(reference.AsSpan(0x80000).ToArray(), built.OutputBytes[0x80000..].ToArray());
        GoldenAssert.AssertValueEqualsGolden(selection == AbCtrlRamBankSelection.B ? reference[0x25610] : bytes["replace-ctrlram-normal"][0],
            built.OutputBytes.Span[0x25610]);
        if (selection != AbCtrlRamBankSelection.A)
        {
            GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][0], built.OutputBytes.Span[0x65610]);
        }
        else
        {
            GoldenAssert.AssertValueEqualsGolden(reference[0x65610], built.OutputBytes.Span[0x65610]);
        }
        Assert.Equal(0x100000, built.Report.SourceEnvelope?.ActualOutputLength);
        Assert.Equal(0x80000, built.Report.SourceEnvelope?.LayoutTemplateCapacity);
    }

    /// <summary>Even after A succeeds, a B tool or version postcondition failure discards the whole Build.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SecondBankFailurePreventsCommitAfterSuccessfulPreview(bool corruptBackup)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }

        byte[] original = AbCtrlRamAuthoringTests.Inputs().Bytes[CompositionSlotIds.ReplaceBase];
        CountingProcessor processor = new(ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor) { FailOnCall = 4, CorruptBackup = corruptBackup };
        Writer writer = new();
        CompositionRunService service = Service(original, processor, writer);
        CompositionRunRequest request = Request(PrepareBankCapability(original, AbCtrlRamBankSelection.Both, editVersions: true));
        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, TestContext.Current.CancellationToken));
        AssertSucceeded(preview);
        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));
        Assert.NotEqual(CompositionExecutionStatus.Succeeded, build.Status);
        Assert.Contains(build.Report.Issues, issue => issue.Code == (corruptBackup ? "test.version-invalid" : "test.tool.failure"));
        Assert.Equal(4, processor.Calls);
        Assert.Equal(0, writer.Count);
        Assert.False(writer.Bytes.Length > 0);
    }

    /// <summary>Existing input/final validators receive their bank's Reference and restored local view.</summary>
    [Theory]
    [InlineData("uniform")]
    [InlineData("authority")]
    [InlineData("expected-address")]
    public async Task ParentValidationIsForwardedAtOriginalStage(string rule)
    {
        byte[] reference = AbCtrlRamAuthoringTests.Inputs().Bytes[CompositionSlotIds.ReplaceBase];
        reference[0x3000] = 1;
        reference[0x3001] = 2;
        reference[0x43000] = reference[0x43001] = 0;
        // Keep A/B references distinct while exercising the local immutable Reference validator.
        reference[0x6F100] ^= 0x51;
        CompiledValidationRequirement validation = rule switch
        {
            "uniform" => CompiledValidationRequirements.RejectUniformInputRanges("uniform", CompiledValidationSeverity.Error,
                "test.uniform", "reference-base", [new ByteRange(0x3000, 2)]),
            "authority" => CompiledValidationRequirements.FirmwareConfigBackupPlacementAuthority("authority", "test.authority",
                "test.inactive", "reference-base", new ByteRange(0x2E000, 0x1000), 0x1000),
            _ => CompiledValidationRequirements.FirmwareConfigBackupExpectedAddress("expected", "test.expected", 0x2D000),
        };
        // Synthetic validation obligations test forwarding; they do not add a production/profile admission.
        ResolvedCapability capability = PrepareBankCapability(reference, AbCtrlRamBankSelection.B, extraValidation: validation);
        CountingProcessor processor = new(new PassthroughProcessor());
        Writer writer = new();
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await Service(reference, processor, writer).PreviewOrBuildAsync(Request(capability), build: false, TestContext.Current.CancellationToken));
        if (rule == "uniform")
        {
            Assert.NotEqual(CompositionExecutionStatus.Succeeded, result.Status);
            Assert.Contains(result.Report.Issues, static issue => issue.Code == "test.uniform");
            Assert.Equal(0, processor.Calls);
        }
        else
        {
            AssertSucceeded(result);
            Assert.Equal(1, processor.Calls);
            if (rule == "expected-address")
            {
                Assert.Contains(result.Report.Issues, static issue => issue.Code == "test.expected" && issue.Severity == "warning");
            }
        }

        Assert.Equal(0, writer.Count);
    }

    internal static ResolvedCapability PrepareBankCapability(byte[] reference, AbCtrlRamBankSelection banks,
        bool editVersions = false, CompiledValidationRequirement? extraValidation = null)
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = reference;
        AbCtrlRamDraftState draft = new(banks, editVersions ? new(0x21, 0x32) : null,
            editVersions ? new(0x29, 0x41) : null);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes, draft);
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        ResolvedCapability capability = prepared.AcceptedSession!.ExactCapability!;
        if (!editVersions && extraValidation is null)
        {
            return capability;
        }

        // Synthetic obligations retain the IC-compiled plan and every local immutable Reference.
        CompiledComposition original = capability.CompiledComposition;
        IcPhysicalMapCompilationContext physical = Assert.IsType<IcPhysicalMapCompilationContext>(original.V2Details.Provenance.Context);
        IcReferenceBankCompilationContext bankContext = Assert.IsType<IcReferenceBankCompilationContext>(physical.BankReference);
        CompiledReferenceBank[] selected = [.. bankContext.Banks.Select(bank =>
        {
            CompiledValidationRequirement[] validations = extraValidation is not null ? [extraValidation] :
            [
                .. bank.LocalComposition.V2Details.Provenance.ValidationRequirements.Select(static validation =>
                    validation is CompiledFirmwareConfigBackupVersionValidation version
                        ? CompiledValidationRequirements.FirmwareConfigBackupVersion(version.RuleId,
                            "test.version-invalid", "test.version-mismatch", version.FirmwareVersion, version.FirmwareSubVersion)
                        : validation),
            ];
            CompiledComposition local = WithValidations(bank.LocalComposition,
                bank.LocalComposition.V2Details.Provenance.Context, validations);
            return new CompiledReferenceBank(bank.BankId, bank.WorkspaceId, bank.OutputRange, bank.Reference, local);
        })];
        IcCompilationIdentity identity = Assert.IsType<IcCompilationIdentity>(physical.IcIdentity);
        IcReferenceBankCompilationContext context = new(identity, bankContext.LayoutComposition, bankContext.Reference,
            original.Plan, selected, bankContext.LocalBankRange, bankContext.FinalizationKind);
        IcPhysicalMapCompilationContext outer = new(identity, physical.ModeId, physical.MapId, physical.Geometry,
            physical.Banks, physical.TopologySelection, physical.SourceEnvelope,
            bankReference: context, topologyRequirement: physical.TopologyRequirement,
            nvtEndFlagResolution: physical.NvtEndFlagResolution, resolvedMetadataStructures: physical.ResolvedMetadataStructures,
            displayName: physical.DisplayName, metadataMap: physical.MetadataMap, capturedArtifacts: physical.CapturedArtifacts,
            resolvedMap: physical.ResolvedMap);
        CompiledComposition compiled = WithValidations(original, outer, selected.SelectMany(bank =>
            bank.LocalComposition.V2Details.Provenance.ValidationRequirements.Select(validation =>
                new CompiledBankScopedValidation(bank, validation))));
        RuntimeReferenceCompilationProof proof = Proof(compiled);
        return BootstrapTestHost.Canonical.Catalog.ResolveDynamicRoute(capability.Identity.RouteId).Route!
            .BindCompilation(compiled, capability.MetadataPlan.Definition, proof);
    }

    private static CompiledComposition WithValidations(CompiledComposition original, V2CompilationContext context,
        IEnumerable<CompiledValidationRequirement> validations)
    {
        V2CompiledCompositionDetails details = original.V2Details;
        V2CompilationProvenance source = details.Provenance;
        V2CompilationProvenance provenance = new(Assert.IsType<IcCompilationIdentity>(source.IcIdentity), context,
            source.Promotion, source.ProfileEvidenceRefs, validations, source.RequiredCapabilities);
        V2CompiledCompositionDetails replacement = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
            details.CompositionKind, provenance, details.InputContract, details.RegionAccessContract,
            details.OutputNamingRequirement, details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab);
        return original.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable
            ? CompiledComposition.CreateV2RuntimeExecutable(original.Plan, replacement)
            : CompiledComposition.CreateV2(original.Plan, replacement);
    }

    private static CompositionRunRequest Request(ResolvedCapability capability)
    {
        CompiledComposition composition = capability.CompiledComposition;
        InputArtifactBinding[] bindings = [.. composition.V2Details.InputContract.SpaceBindings
            .Where(binding => !CompositionRunService.IsPrivateBankReference(composition, binding.AddressSpaceId))
            .Select(binding => new InputArtifactBinding(binding.AddressSpaceId, binding.AddressSpaceId,
                binding.AddressSpaceId, binding.AddressSpaceId + ".bin",
                composition.V2Details.InputContract.Slots.Single(slot => slot.SlotId == binding.SlotId).ArtifactClass))];
        return new CompositionRunRequest("ab-runtime", composition, bindings, "ab-replaced.bin",
            icNumberSelection: Selection(), outputFileNameIsOverride: true, resolvedCapability: capability);
    }

    private static CompositionRunService Service(byte[] reference, IExternalProcessor processor, Writer writer)
    {
        return new CompositionRunService(new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["reference-base"] = reference,
            ["replace-ctrlram-nf"] = [0xA5],
        }), new FakeClock(Enumerable.Repeat(new DateTimeOffset(2026, 9, 22, 0, 0, 0, TimeSpan.Zero), 20)), writer, processor);
    }

    private static void AssertSucceeded(CompositionRunResult result)
    {
        Assert.True(result.Status == CompositionExecutionStatus.Succeeded,
            string.Join("; ", result.Report.Issues.Select(static issue => issue.Code + ": " + issue.Message)));
    }

    internal static RuntimeReferenceCompilationProof Proof(CompiledComposition composition)
    {
        IReferenceBankCompilationContext context = composition.V2Details.Provenance.PhysicalContext.BankReference!;
        return RuntimeReferenceCompilationProof.CreateBankReplace(composition, context.Banks.ToDictionary(static bank => bank.BankId, static _ => ToolPlan()));
    }

    private static LegacyCombinerPostbuildCommandPlan ToolPlan()
    {
        Assert.True(LegacyCombinerPostbuildCatalog.TryGetDefaultProfile("NT51929", out LegacyCombinerPostbuildProfile? profile));
        return profile!.ResolvePlan(Selection());
    }

    private static IcNumberSelection Selection()
    {
        return new(IcNumberInputMode.SingleSelector, ["single"]);
    }

    private sealed class CountingProcessor(IExternalProcessor? inner) : IExternalProcessor
    {
        public int Calls { get; private set; }
        public int? FailOnCall { get; init; }
        public bool CorruptBackup { get; init; }
        public async ValueTask<ExternalProcessorResult> TransformAsync(ExternalProcessorRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            if (inner is null || (Calls == FailOnCall && !CorruptBackup))
            {
                return ExternalProcessorResult.Failed([new CompositionIssue("test.tool.failure", "Deliberate tool failure.")]);
            }

            ExternalProcessorResult result = await inner.TransformAsync(request, cancellationToken);
            if (Calls == FailOnCall && CorruptBackup && result.Succeeded)
            {
                byte[] output = result.OutputBytes.ToArray();
                Assert.True(FirmwareConfigMetadataReader.TryReadBackup(output, out FirmwareConfigMetadata metadata));
                output[checked((int)metadata.StructureStart) + FirmwareConfigLayout.FirmwareVersionBarOffset] ^= 1;
                return ExternalProcessorResult.Success(output, result.ChangedRanges, result.ExecutedCommands);
            }

            return result;
        }
    }

    private sealed class PassthroughProcessor : IExternalProcessor
    {
        public ValueTask<ExternalProcessorResult> TransformAsync(ExternalProcessorRequest request, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
        }
    }

    private sealed class Writer : ICompositionOutputWriter
    {
        public int Count { get; private set; }
        public byte[] Bytes { get; private set; } = [];
        public ValueTask<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitAsync(string fileName, ReadOnlyMemory<byte> outputBytes, CancellationToken cancellationToken)
        {
            Count++;
            Bytes = outputBytes.ToArray();
            return ValueTask.FromResult<(CompositionOutputCommitReceipt?, CompositionRefusal?)>((CompositionOutputCommitReceipt.CreateLoose("committed:" + fileName, fileName, outputBytes.Span), null));
        }
    }
}
