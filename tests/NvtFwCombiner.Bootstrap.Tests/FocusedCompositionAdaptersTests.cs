using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Branch = NvtFwCombiner.Application.ExternalTools.LegacyCombinerPostbuildBranch;
using static NvtFwCombiner.Application.Composition.CompositionPlanningIssueCodes;
using static NvtFwCombiner.Bootstrap.Tests.BootstrapTestData;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Focused composition-adapter tests for report generation around gated workflows.</summary>
public sealed class FocusedCompositionAdaptersTests
{
    /// <summary>Execution is reachable only through the accepted-session Application port.</summary>
    [Fact]
    public void GeneralFacadesExposeTypedDraftsWithoutRawMappingOverloads()
    {
        MethodInfo[] publicStaticRuns =
        [
            .. typeof(CompositionExecutionExperience)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(static method => method.Name.StartsWith("Run", StringComparison.Ordinal)),
        ];
        MethodInfo execution = Assert.Single(
            typeof(ICompositionExecution).GetMethods(),
            static method => method.ReturnType == typeof(ValueTask<CompositionRunResult>));

        Assert.Empty(publicStaticRuns);
        Assert.Equal("ExecuteAsync", execution.Name);
        Assert.Collection(
            execution.GetParameters(),
            static parameter => Assert.Equal(
                typeof(AcceptedCompositionExecutionRequest),
                parameter.ParameterType),
            static parameter => Assert.Equal(
                typeof(CompositionRunProgressFeed),
                parameter.ParameterType),
            static parameter => Assert.Equal(
                typeof(CancellationToken),
                parameter.ParameterType));
    }

    /// <summary>General Replace Preview/Build crosses workflow boundaries as explicit entry points.</summary>
    [Fact]
    public void GeneralReplaceRunBoundaryDoesNotExposeBooleanActionAdapters()
    {
        MethodInfo execution = Assert.Single(
            typeof(CompositionExecutionExperience).GetMethods(
                BindingFlags.NonPublic | BindingFlags.Instance),
            static method => method.Name == "ExecuteGeneralReplaceAsync");

        Assert.DoesNotContain(
            execution.GetParameters(),
            static parameter => parameter.ParameterType == typeof(bool));
    }


    private sealed class CountingExternalProcessor : IExternalProcessor
    {
        internal int CallCount { get; private set; }

        public ValueTask<ExternalProcessorResult> TransformAsync(
            ExternalProcessorRequest request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes.ToArray(), [], []));
        }
    }

    private sealed class InspectingExternalProcessor : IExternalProcessor
    {
        private readonly Func<ExternalProcessorRequest, ExternalProcessorResult> _transform;

        internal InspectingExternalProcessor(Func<ExternalProcessorRequest, ExternalProcessorResult> transform)
        {
            _transform = transform;
        }

        internal int CallCount { get; private set; }

        public ValueTask<ExternalProcessorResult> TransformAsync(
            ExternalProcessorRequest request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(_transform(request));
        }
    }

    /// <summary>Verifies Standard Merge reads its DP source view and ignores a non-authoritative trailing byte.</summary>
    [Fact]
    public async Task StandardMergePreviewIgnoresNonAuthoritativeDpTail()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-dp-length");
        byte[] dp = File.ReadAllBytes(GoldenArtifactPath("51926", "dp-input", caseId: "nt51926-gen-flash"));
        Array.Resize(ref dp, dp.Length + 1);
        dp[^1] = 0xA5;
        string dpPath = workspace.Write("dp-nonstandard.bin", dp);
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["dp-input"] = dpPath,
            ["tp-input"] = GoldenArtifactPath("51926", "tp-input", caseId: "nt51926-gen-flash"),
        };

        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            "NT51926",
            slotPaths,
            build: false,
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash")))).ToLowerInvariant(),
            result.OutputSha256);
        using var document = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Empty(document.RootElement.GetProperty("Issues").EnumerateArray());
    }

    /// <summary>Verifies firmware metadata exposes display-ready postbuild category names outside the UI layer.</summary>
    [Fact]
    public void FirmwareConfigMetadataShortensPostbuildSetupCategoryForDisplay()
    {
        FirmwareConfigMetadataSnapshot? metadata = BuiltInFirmwareInspection.TryReadFirmwareConfigMetadata(CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection,
            "NT51926",
            GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));

        Assert.NotNull(metadata);
        byte[] image = File.ReadAllBytes(GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, out FirmwareConfigMetadata backup));
        Assert.Equal(backup.StructureStart, metadata.FirmwareConfigBackupStart);
        Assert.Equal("1.4.1", metadata.CommonFwVersion);
        Assert.Equal(0x02, metadata.ChipNumber);
        Assert.Equal("51926_1.4.1", metadata.PostbuildCategory);
    }

    /// <summary>Uses a unique NVT FWConfig Backup to map the verified chip number to a planner token.</summary>
    [Fact]
    public void FirmwareContextSuggestionUsesVerifiedNvtBackupAndApprovedBranch()
    {
        FirmwareContextSuggestion? suggestion = FirmwareInspectionTestSupport.TryReadFirmwareContextSuggestion(
            "NT51926",
            GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));

        Assert.NotNull(suggestion);
        Assert.Equal("NT51926", suggestion.IcId);
        Assert.Equal((byte)0x02, suggestion.ChipNumber);
        Assert.Equal("cascade", suggestion.NumberToken);
        Assert.Equal("1.4.1", suggestion.CommonFwVersion);
    }

    /// <summary>Uses canonical Backup facts when the TP Overview primary cross-check differs.</summary>
    [Fact]
    public void FirmwareContextSuggestionKeepsBackupAuthorityWhenPrimaryDiffers()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-fwconfig-mismatch");
        byte[] bytes = File.ReadAllBytes(GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));
        Assert.True(BuiltInTpFlashMapCatalog.TryFind("NT51926", out TpFlashMapProfile? flashMap));
        long firmwareConfigStart = flashMap!.FirmwareConfigPrimaryStart;
        bytes[checked((int)firmwareConfigStart + FirmwareConfigLayout.ChipNumberOffset)] = 0x01;
        string path = workspace.Write("fwconfig-mismatch.bin", bytes);

        FirmwareContextSuggestion? suggestion = FirmwareInspectionTestSupport.TryReadFirmwareContextSuggestion(
            "NT51926",
            path);

        Assert.NotNull(suggestion);
        Assert.Equal((byte)0x02, suggestion.ChipNumber);
        Assert.Equal("cascade", suggestion.NumberToken);
        Assert.Equal("1.4.1", suggestion.CommonFwVersion);
    }

    /// <summary>Number suggestions use the effective runtime profile and only offer a registered V2 route.</summary>
    [Fact]
    public void FirmwareContextSuggestionUsesEffectiveProfileAndRegisteredV2Route()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-effective-number-suggestion");
        byte[] bytes = File.ReadAllBytes(GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(bytes, out FirmwareConfigMetadata metadata));
        int start = checked((int)metadata.StructureStart);
        bytes[start + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 2;
        bytes[start + FirmwareConfigLayout.CommonFwMinorVersionOffset] = 0;
        bytes[start + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = 0;
        bytes[start + FirmwareConfigLayout.ChipNumberOffset] = 1;
        string path = workspace.Write("fw200-single.bin", bytes);

        FirmwareContextSuggestion suggestion = Assert.IsType<FirmwareContextSuggestion>(
            FirmwareInspectionTestSupport.TryReadFirmwareContextSuggestion("NT51926", path));

        Assert.Equal("single", suggestion.NumberToken);
        Assert.Equal("2.0.0", suggestion.CommonFwVersion);
        // NT51928 has a different declared end flag; use its own layout coordinates.
        bytes.AsSpan(start, 0x1000).CopyTo(bytes.AsSpan(0x34000));
        bytes.AsSpan(start + 0xFFC, 4).Clear();
        string nt51928Path = workspace.Write("nt51928-fw200-single.bin", bytes);
        FirmwareContextSuggestion nt51928Suggestion = Assert.IsType<FirmwareContextSuggestion>(
            FirmwareInspectionTestSupport.TryReadFirmwareContextSuggestion("NT51928", nt51928Path));
        Assert.Equal("NT51928", nt51928Suggestion.IcId);
        Assert.Equal("single", nt51928Suggestion.NumberToken);
        Assert.Equal("2.0.0", nt51928Suggestion.CommonFwVersion);
    }

    /// <summary>Unmodified Base images pin the UI suggestion and its effective postbuild selection.</summary>
    [Theory]
    [InlineData("NT51923", "nfc.nt51923.ctrlram-postbuild-v1", Branch.SingleChip, "nt51923-fw141-single-auto-prj-662-20260717", "tp-input", "single", 1, "1.4.1", 0x6005)]
    [InlineData("NT51923", "nfc.nt51923.ctrlram-postbuild-v1", Branch.Cascade, "nt51923-fw141-cascade3-auto-prj-734-20260717", "tp-input", "cascade", 3, "1.4.1", 0x4C03)]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-fw1.4.1", Branch.SingleChip, "nt51926-fw141-single-auto-prj-747-20260717", "tp-input", "single", 1, "1.4.1", 0x136E)]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-fw1.4.1", Branch.Cascade, "nt51926-fw141-cascade2-auto-prj-597-20260717", "tp-input", "cascade", 2, "1.4.1", 0x5102)]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-v1", Branch.SingleChip, "nt51926-fw200-single-auto-prj-597-20260718", "tp-input", "single", 1, "2.0.0", 0x1309)]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-v1", Branch.Cascade, "nt51926-fw200-cascade3-auto-prj-597-20260718", "tp-input", "cascade", 3, "2.0.0", 0x1309)]
    [InlineData("NT51917", "nfc.nt51917.ctrlram-postbuild-v1", Branch.SingleChip, "nt51927-fw141-single-auto-prj-529-20260717", "tp-input", "single", 1, "1.4.1", 0x5709)]
    [InlineData("NT51917", "nfc.nt51917.ctrlram-postbuild-v1", Branch.TwoChip, "nt51927-2chip-self-20260705", "reference-base", "2", 2, "1.3.2", 0x1615)]
    [InlineData("NT51917", "nfc.nt51917.ctrlram-postbuild-v1", Branch.ThreeChip, "nt51927-3chip-self-20260705", "reference-base", "3", 3, "1.4.0", 0x570A)]
    [InlineData("NT51927", "nfc.nt51927.ctrlram-postbuild-v1", Branch.SingleChip, "nt51927-fw141-single-auto-prj-529-20260717", "tp-input", "single", 1, "1.4.1", 0x5709)]
    [InlineData("NT51927", "nfc.nt51927.ctrlram-postbuild-v1", Branch.TwoChip, "nt51927-2chip-self-20260705", "reference-base", "2", 2, "1.3.2", 0x1615)]
    [InlineData("NT51927", "nfc.nt51927.ctrlram-postbuild-v1", Branch.ThreeChip, "nt51927-3chip-self-20260705", "reference-base", "3", 3, "1.4.0", 0x570A)]
    [InlineData("NT51928", "nfc.nt51928.ctrlram-postbuild-v1", Branch.TwoChip, "nt51928-gen-flash", "expected-output", "2", 2, "1.3.2", 0xF206)]
    // NT51928 non-NB shares the 212 KiB TP input with NT51927. The full Flash containers differ.
    [InlineData("NT51928", "nfc.nt51928.ctrlram-postbuild-v1", Branch.SingleChip, "nt51927-fw141-single-auto-prj-529-20260717", "tp-input", "single", 1, "1.4.1", 0x5709)]
    [InlineData("NT51919", "nfc.nt51919.ctrlram-postbuild-v1", Branch.SingleChip, "nt51929-fw200-single-auto-prj-594-20260717", "tp-input", "single", 1, "2.0.0", 0x4703)]
    [InlineData("NT51929", "nfc.nt51929.ctrlram-postbuild-v1", Branch.SingleChip, "nt51929-fw200-single-auto-prj-594-20260717", "tp-input", "single", 1, "2.0.0", 0x4703)]
    [InlineData("NT51932", "nfc.nt51932.ctrlram-postbuild-v1", Branch.Cascade, "nt51932-fw200-cascade3-auto-prj-525-20260718", "tp-input", "cascade_2to8", 3, "2.0.0", 0x5601)]
    [InlineData("NT51950", "nfc.nt51950.ctrlram-postbuild-v1", Branch.SingleChip, "nt51950-fw200-single-auto-prj-676-20260717", "tp-input", "single", 1, "2.0.0", 0x4A06)]
    [InlineData("NT51950", "nfc.nt51950.ctrlram-postbuild-v1", Branch.Cascade, "nt51951-fw200-cascade2-auto-prj-599-20260731", "tp-firmware-input", "cascade", 2, "2.0.0", 0x1364)]
    [InlineData("NT51951", "nfc.nt51951.ctrlram-postbuild-v1", Branch.SingleChip, "nt51951-fw200-single-auto-prj-695-20260718", "tp-input", "single", 1, "2.0.0", 0x5901)]
    [InlineData("NT51951", "nfc.nt51951.ctrlram-postbuild-v1", Branch.Cascade, "nt51951-fw200-cascade2-auto-prj-599-20260731", "tp-firmware-input", "cascade", 2, "2.0.0", 0x1364)]
    public async Task FirmwareContextSuggestionMatchesExistingCtrlRamBases(
        string icId, string processorId, Branch branch, string caseId, string artifactId,
        string token, byte chipCount, string version, ushort projectId)
    {
        JsonElement golden = caseId switch
        {
            "nt51928-gen-flash" => CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.StandardMerge, caseId),
            "nt51927-2chip-self-20260705" or "nt51927-3chip-self-20260705" =>
                CanonicalGoldenTestData.LoadDirectEvidenceCase(ExperienceIds.CtrlRamReplace, caseId),
            _ => CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace, caseId),
        };
        string path = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(golden, artifactId));

        FirmwareInspectionBatchResult batch = await BootstrapTestHost.Services.FirmwareInspectionExperience
            .InspectFirmwareBatchAsync(icId,
                [new FirmwareInspectionSnapshotInput(CompositionSlotIds.ReplaceBase, path,
                    CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                    CtrlRamReplaceAddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                TestContext.Current.CancellationToken);
        FirmwareInspectionSnapshot inspection = batch.InspectionsById[CompositionSlotIds.ReplaceBase];

        Assert.Equal(new FirmwareContextSuggestion(icId, token, chipCount, version, projectId), inspection.ContextSuggestion);
        LegacyCombinerPostbuildProfile profile = Assert.Single(PostbuildTestCatalog.GetProfiles(icId),
            candidate => candidate.ProcessorId == processorId);
        Assert.Equal(profile.DisplayCategory, inspection.FirmwareConfig?.PostbuildCategory);
        Assert.Contains(profile.PlanSelectors, selector => selector.Branch == branch && selector.Token == token);
    }

    /// <summary>Firmware display readers fail closed when the selected image disappears before reading.</summary>
    [Fact]
    public void FirmwareMetadataReadersRejectMissingImage()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-missing-metadata");
        string missing = workspace.PathFor("missing.bin");

        Assert.Null(FirmwareInspectionTestSupport.TryReadDpVersionMetadata("NT51950", missing));
        Assert.Null(FirmwareInspectionTestSupport.TryReadCmiDpCodeMetadata("NT51950", missing));
        Assert.Null(BuiltInFirmwareInspection.TryReadFirmwareConfigMetadata(CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, "NT51926", missing));
        Assert.Null(FirmwareInspectionTestSupport.TryReadFirmwareContextSuggestion("NT51926", missing));
    }

    /// <summary>Uses the selected TP NVT FWConfig ChipNumber to resolve NT51950's 1IC CMI location.</summary>
    [Fact]
    public void Nt51950CmiMetadataRequiresTpNvtFirmwareConfig()
    {
        string dpPath = GoldenArtifactPath("51950", "dp-input", caseId: "51950-dp-256k", variantOrVersion: "dp-256k");
        string tpPath = GoldenArtifactPath("51950", "tp-input", caseId: "51950-dp-256k", variantOrVersion: "dp-256k");

        Assert.Null(FirmwareInspectionTestSupport.TryReadCmiDpCodeMetadata("NT51950", dpPath));

        CmiDpCodeMetadata metadata = Assert.IsType<CmiDpCodeMetadata>(
            FirmwareInspectionTestSupport.TryReadCmiDpCodeMetadata(
                "NT51950",
                dpPath,
                tpPath));

        Assert.Equal(0x3B016, metadata.Register16Offset);
        Assert.Equal(576, metadata.JiraNumber);
        Assert.Equal("AUTO_PRJ-576", metadata.JiraBadge);
    }

    /// <summary>General Replace mappings fail closed after the production V1 compiler is retired.</summary>
    [Fact]
    public async Task GeneralReplaceBuildFailsClosedWithoutMutatingTheBase()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-general");
        byte[] baseBytes = CreatePattern(0x40000, 0x20);
        byte[] replacementBytes = [0xA5, 0x5A];
        string basePath = workspace.Write("base.bin", baseBytes);
        string replacementPath = workspace.Write("replacement.bin", replacementBytes);
        string outputPath = workspace.PathFor("out.bin");
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
        };

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralReplaceAsync(
            BootstrapTestHost.Canonical,
            "NT51950",
            "single",
            slotPaths,
            GeneralTestDraftFactory.CreateReplaceDraft([
                GeneralTestDraftFactory.ReplaceFile("general-map-1", replacementPath, "0x00100", "0x2"),
            ]),
            savedRulePolicy: null,
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Contains(
            prepared.Issues,
            issue => issue.Code == ReplaceWorkflowNotSupported);
        Assert.False(File.Exists(outputPath));
        Assert.Equal(baseBytes, await File.ReadAllBytesAsync(basePath, TestContext.Current.CancellationToken));
    }

    /// <summary>General Replace TP mappings do not fall back to the retired V1 compiler.</summary>
    [Fact]
    public async Task GeneralReplaceTpPreviewFailsClosed()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-general-tp");
        string basePath = GoldenArtifactPath("51950", "expected-output", caseId: "51950-dp-256k", variantOrVersion: "dp-256k");
        string replacementPath = workspace.PathFor("replacement.bin");
        byte[] baseBytes = File.ReadAllBytes(basePath);
        File.WriteAllBytes(replacementPath, baseBytes[0x22C00..0x22C02]);
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
        };

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralReplaceAsync(
            BootstrapTestHost.Canonical,
            "NT51950",
            "single",
            slotPaths,
            GeneralTestDraftFactory.CreateReplaceDraft([
                GeneralTestDraftFactory.ReplaceFile("general-map-1", replacementPath, "0x22C00", "0x2"),
            ]),
            savedRulePolicy: null,
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Contains(
            prepared.Issues,
            issue => issue.Code == ReplaceWorkflowNotSupported);
        Assert.Equal(baseBytes, await File.ReadAllBytesAsync(basePath, TestContext.Current.CancellationToken));
    }

    /// <summary>Unsupported General Replace rows fail at routing after input parsing succeeds.</summary>
    [Fact]
    public async Task GeneralReplaceRejectsFwInformationRows()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-general-protected");
        string basePath = workspace.Write("base.bin", CreatePattern(0x40000, 0x20));
        string replacementPath = workspace.Write("replacement.bin", [0xA5]);
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
        };

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralReplaceAsync(
            BootstrapTestHost.Canonical,
            "NT51950",
            "single",
            slotPaths,
            GeneralTestDraftFactory.CreateReplaceDraft([
                GeneralTestDraftFactory.ReplaceFile("general-map-1", replacementPath, "0x36000", "0x1"),
            ]),
            savedRulePolicy: null,
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Contains(
            prepared.Issues,
            issue => issue.Code == ReplaceWorkflowNotSupported);
    }

    /// <summary>FW/bar validity cannot block Common FW interval selection during CtrlRAM Preview.</summary>
    [Fact]
    public async Task CtrlRamReplaceKeepsPostbuildSelectionIndependentFromFirmwareVersionBar()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-invalid-fwbar");
        byte[] baseBytes = File.ReadAllBytes(GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(baseBytes, out FirmwareConfigMetadata backup));
        baseBytes[checked((int)backup.StructureStart + FirmwareConfigLayout.FirmwareVersionBarOffset)] ^= 0x01;

        string basePath = workspace.Write("base-invalid-fwbar.bin", baseBytes);
        string replacementPath = workspace.Write("normal.bin", baseBytes[0x22800..0x25400]);

        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
            ["replace-ctrlram-normal"] = replacementPath,
        };

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51926",
            "cascade",
            ExperienceIds.CtrlRamReplace,
            slotPaths,
            build: false,
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        using var document = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.DoesNotContain(
            document.RootElement.GetProperty("Issues").EnumerateArray(),
            issue => issue.GetProperty("Code").GetString() == ReplaceCtrlRamPostbuildCategoryUnknown);
    }

    /// <summary>TP-version edits execute as plan patches before V2 CtrlRAM postbuild and propagate to Backup.</summary>
    [Fact]
    public async Task CtrlRamReplaceBuildAppliesFirmwareVersionBeforePostbuild()
    {
        const int firmwareConfigSourceStart = 0x22000;
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-fw-version-edit");
        byte[] baseBytes = ReadNt51926Fw200SingleReference();
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(baseBytes, out FirmwareConfigMetadata originalBackup));
        string basePath = workspace.Write("base.bin", baseBytes);
        string replacementPath = workspace.Write("normal.bin", baseBytes[0x22800..0x25400]);
        string outputPath = workspace.PathFor("edited.bin");
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
            ["replace-ctrlram-normal"] = replacementPath,
        };
        var processor = new InspectingExternalProcessor(request =>
        {
            ReadOnlySpan<byte> input = request.InputBytes.Span;
            Assert.Equal(0x27, input[firmwareConfigSourceStart + FirmwareConfigLayout.FirmwareVersionOffset]);
            Assert.Equal(0xD8, input[firmwareConfigSourceStart + FirmwareConfigLayout.FirmwareVersionBarOffset]);
            Assert.Equal(0x04, input[firmwareConfigSourceStart + FirmwareConfigLayout.FirmwareSubVersionOffset]);

            byte[] output = request.InputBytes.ToArray();
            int backupStart = checked((int)originalBackup.StructureStart);
            output[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = 0x27;
            output[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xD8;
            output[backupStart + FirmwareConfigLayout.FirmwareSubVersionOffset] = 0x04;
            return ExternalProcessorResult.Success(output, [], []);
        });

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51926",
            "single",
            slotPaths,
            build: true,
            outputPath: outputPath,
            firmwareVersionEdit: new CtrlRamFirmwareVersionDraftState(0x27, 0x04),
            externalProcessor: processor,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(baseBytes, await File.ReadAllBytesAsync(basePath, TestContext.Current.CancellationToken));
        byte[] outputBytes = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        Assert.Equal(0x27, outputBytes[firmwareConfigSourceStart + FirmwareConfigLayout.FirmwareVersionOffset]);
        Assert.Equal(0xD8, outputBytes[firmwareConfigSourceStart + FirmwareConfigLayout.FirmwareVersionBarOffset]);
        Assert.Equal(0x04, outputBytes[firmwareConfigSourceStart + FirmwareConfigLayout.FirmwareSubVersionOffset]);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(outputBytes, out FirmwareConfigMetadata backup));
        Assert.Equal(0x27, backup.FirmwareVersion);
        Assert.Equal(0xD8, backup.FirmwareVersionBar);
        Assert.Equal(0x04, backup.FirmwareSubVersion);

        using var document = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement[] operations = [.. document.RootElement.GetProperty("Operations").EnumerateArray()];
        int versionPatch = Array.FindIndex(operations, operation =>
            operation.GetProperty("OperationId").GetString() == "patch-fw-version-and-bar");
        int subVersionPatch = Array.FindIndex(operations, operation =>
            operation.GetProperty("OperationId").GetString() == "patch-fw-sub-version");
        int postbuild = Array.FindIndex(operations, operation =>
            operation.GetProperty("Kind").GetString() == "RunExternalProcessor");
        Assert.True(versionPatch >= 0 && subVersionPatch > versionPatch && postbuild > subVersionPatch);
        JsonElement validation = Assert.Single(document.RootElement.GetProperty("Validations").EnumerateArray());
        Assert.Equal("verify-nvt-fwconfig-backup-version", validation.GetProperty("RuleId").GetString());
        Assert.Equal("Passed", validation.GetProperty("Status").GetString());
    }

    /// <summary>A postbuild that does not propagate the confirmed version fails before output publication.</summary>
    [Fact]
    public async Task CtrlRamReplaceBuildRejectsUnpropagatedFirmwareVersion()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-fwconfig-ambiguous");
        byte[] baseBytes = ReadNt51926Fw200SingleReference();
        string basePath = workspace.Write("base.bin", baseBytes);
        string replacementPath = workspace.Write("normal.bin", baseBytes[0x22800..0x25400]);
        string outputPath = workspace.PathFor("not-published.bin");
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
            ["replace-ctrlram-normal"] = replacementPath,
        };
        var processor = new CountingExternalProcessor();

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51926",
            "single",
            slotPaths,
            build: true,
            outputPath: outputPath,
            firmwareVersionEdit: new CtrlRamFirmwareVersionDraftState(0x27, 0x04),
            externalProcessor: processor,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.False(File.Exists(outputPath));
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(baseBytes, await File.ReadAllBytesAsync(basePath, TestContext.Current.CancellationToken));
        using var document = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Contains(
            document.RootElement.GetProperty("Issues").EnumerateArray(),
            issue => issue.GetProperty("Code").GetString() == ReplaceCtrlRamFirmwareVersionOutputMismatch);
    }

    /// <summary>
    /// A selected plan that contradicts readable FWConfig chip count fails before V2 compilation.
    /// </summary>
    [Fact]
    public async Task CtrlRamReplaceBuildWithFirmwareCountMismatchFailsClosed()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench-fw-version-preserve");
        byte[] baseBytes = File.ReadAllBytes(GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));
        string basePath = workspace.Write("base.bin", baseBytes);
        string replacementPath = workspace.Write("normal.bin", baseBytes[0x22800..0x25400]);
        string outputPath = workspace.PathFor("preserved.bin");
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = basePath,
            ["replace-ctrlram-normal"] = replacementPath,
        };

        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation preparation =
            BootstrapTestHost.Services.CtrlRamAuthoring.PrepareSession(
            session,
            "NT51926",
            "single",
            slotPaths,
            slotPaths.ToDictionary(
                static pair => pair.Key,
                static pair => File.ReadAllBytes(pair.Value),
                StringComparer.Ordinal),
            firmwareVersionEdit: null);

        Assert.False(preparation.Succeeded);
        Assert.Null(preparation.AcceptedSession);
        Assert.False(File.Exists(outputPath));
        Assert.Equal(ReplaceCtrlRamIcNumberMismatch, Assert.Single(preparation.Issues).Code);
        Assert.Equal(baseBytes, await File.ReadAllBytesAsync(basePath, TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies TP FW version editing is rejected for a CtrlRAM preview before any firmware processing starts.</summary>
    [Fact]
    public async Task CtrlRamReplacePreviewRejectsFirmwareVersionEdit()
    {
        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
                "NT51926",
                "single",
                ExperienceIds.CtrlRamReplace,
                new Dictionary<string, string>(StringComparer.Ordinal),
                build: false,
                TestContext.Current.CancellationToken,
                ctrlRamFirmwareVersionEdit: new CtrlRamFirmwareVersionDraftState(0x27, 0x04)).AsTask());

        Assert.Contains("CtrlRAM Replace Build", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Verifies gated Replace reports can summarize missing inputs without throwing.</summary>
    [Fact]
    public async Task GeneralReplacePlanningReportIncludesMissingInputSummary()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-workbench");
        string missingBase = workspace.PathFor("missing-base.bin");
        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal)
        {
            ["replace-base"] = missingBase,
        };

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralReplaceAsync(
            BootstrapTestHost.Canonical,
            "NT51926",
            "single",
            slotPaths,
            GeneralTestDraftFactory.CreateReplaceDraft([]),
            savedRulePolicy: null,
            CancellationToken.None);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Equal(InputArtifactReadFailed, Assert.Single(prepared.Issues).Code);
    }

    /// <summary>An unknown IC DP Replace stays blocked without projecting legacy flash-map operations.</summary>
    [Fact]
    public void UnsupportedDpReplaceHasNoExecutableProfile()
    {
        Assert.False(BootstrapTestHost.Services.CompositionCapabilityExperience
            .IsReplaceWorkflowAvailable("NT00000", ExperienceIds.DpReplace));
    }

    private static byte[] ReadNt51926Fw200SingleReference()
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51926-fw200-single-auto-prj-597-20260718");
        JsonElement expected = goldenCase.GetProperty("artifacts").EnumerateArray().Single(artifact =>
            artifact.GetProperty("role").GetString() == "expected");
        return File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(expected));
    }

}
