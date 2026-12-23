// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.FlashMaps;

/// <summary>Exercises fallback reading, notice publication and immutable write authority.</summary>
public sealed partial class FirmwareNvtEndFlagFallbackTests
{
    /// <summary>A fallback notice names the bank and found position and never appears on a declared hit.</summary>
    [Theory]
    [InlineData("standard-base", NvtEndFlagTestData.MovedMarker, true)]
    [InlineData("tp-input", NvtEndFlagTestData.MovedMarker, true)]
    [InlineData("a-bank", NvtEndFlagTestData.MovedMarker, true)]
    [InlineData("b-bank", NvtEndFlagTestData.MovedMarker, true)]
    [InlineData("a-bank", NvtEndFlagTestData.DeclaredMarker, false)]
    public void ReadEvidencePublishesOnlyFallbackNotices(string bank, int marker, bool expectedFallback)
    {
        ArgumentNullException.ThrowIfNull(bank);
        byte[] image = NvtEndFlagTestData.Image(marker);

        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, Resolution(), out FirmwareConfigMetadata metadata, out int count));

        Assert.Equal(1, count);
        Assert.Equal(expectedFallback, metadata.UsesNvtEndFlagFallback);
        CompositionIssue? notice = FirmwareConfigMetadataReader.CreateFallbackNotice(metadata, bank);
        Assert.Equal(expectedFallback, notice is not null);
        Assert.True(notice is null || (notice.Severity == CompositionIssueSeverity.Warning &&
            notice.OperationId == bank && notice.Message.Contains($"0x{marker:X}", StringComparison.Ordinal)));
    }

    /// <summary>Each bank independently resolves a declared hit or a moved flag in its own coordinates.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void BothBanksUseOneArtifactLocalProcess(bool movedA, bool movedB)
    {
        byte[] image = [.. NvtEndFlagTestData.Image(movedA ? NvtEndFlagTestData.MovedMarker : NvtEndFlagTestData.DeclaredMarker),
            .. NvtEndFlagTestData.Image(movedB ? NvtEndFlagTestData.MovedMarker : NvtEndFlagTestData.DeclaredMarker)];

        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image.AsSpan(0, NvtEndFlagTestData.Capacity), Resolution(), out FirmwareConfigMetadata a, out _));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image.AsSpan(NvtEndFlagTestData.Capacity), Resolution(), out FirmwareConfigMetadata b, out _));

        Assert.Equal(movedA, a.UsesNvtEndFlagFallback);
        Assert.Equal(movedB, b.UsesNvtEndFlagFallback);
        Assert.Equal(movedA ? 0x2000 : 0x3000, a.StructureStart);
        Assert.Equal(movedB ? 0x2000 : 0x3000, b.StructureStart);
    }

    /// <summary>A declared hit returns identical metadata even beside valid moved Backups and Display markers.</summary>
    [Fact]
    public void DeclaredHitKeepsCompleteMetadataUnchanged()
    {
        byte[] image = NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, Resolution(), out FirmwareConfigMetadata original, out _));
        NvtEndFlagTestData.WriteBackup(image, NvtEndFlagTestData.MovedMarker);
        NvtEndFlagTestData.WriteBackup(image, 0x6FFC);

        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, Resolution(), out FirmwareConfigMetadata actual, out int count));

        Assert.Equal(original, actual);
        Assert.Equal(1, count);
        Assert.Null(FirmwareConfigMetadataReader.CreateFallbackNotice(actual, "standard-base"));
    }

    /// <summary>A declared source address cannot grant write authority to a fallback Backup.</summary>
    [Fact]
    public void VersionWritePlanRefusesFallback()
    {
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker),
            Resolution(), out FirmwareConfigMetadata declared, out _));
        _ = FirmwareConfigVersionWritePlan.CreateFromCanonicalBackup(declared, declared.StructureStart, 0x28, 1);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(NvtEndFlagTestData.Image(), Resolution(), out FirmwareConfigMetadata metadata, out _));

        ArgumentException error = Assert.Throws<ArgumentException>(() => FirmwareConfigVersionWritePlan.CreateFromCanonicalBackup(metadata, declared.StructureStart, 0x28, 1));

        Assert.Contains(FirmwareNvtEndFlag.FallbackWriteRefusalCode, error.Message, StringComparison.Ordinal);
        Assert.Equal(FirmwareNvtEndFlag.FallbackWriteRefusalCode,
            FirmwareConfigMetadataReader.CreateFallbackWriteRefusal(metadata, "postbuild")!.Code);
    }

    /// <summary>A declared marker passes inspection without a fallback notice or blocking error.</summary>
    [Theory]
    [InlineData(NvtEndFlagTestData.DeclaredMarker, 0)]
    public void DeclaredTpMarkerPassesInspectionWithoutFallbackNotice(int marker, int notices)
    {
        CompiledComposition composition = Composition();

        CompiledInputArtifactInspectionResult result = CompiledInputArtifactInspectionService.Inspect(
            composition, "tp-input", NvtEndFlagTestData.Image(marker));

        Assert.False(result.BlocksBuild);
        Assert.Equal(notices, result.Findings.Count(static finding => finding.Identity.IssueCode == FirmwareConfigMetadataReader.FallbackNoticeCode));
        Assert.All(result.Findings, static finding => Assert.NotEqual(CompositionIssueSeverity.Error, finding.Severity));
    }

    /// <summary>Preview reports a fallback once and preserves the complete copied bytes.</summary>
    [Theory]
    [InlineData(NvtEndFlagTestData.MovedMarker, 1)]
    [InlineData(NvtEndFlagTestData.DeclaredMarker, 0)]
    public async Task PreviewPublishesOneFallbackNoticeWithoutChangingBytes(int marker, int notices)
    {
        byte[] image = NvtEndFlagTestData.Image(marker);
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]> { ["tp"] = image }),
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddSeconds(1)]));
        CompositionRunRequest request = new("fallback-read", Composition(),
            [new InputArtifactBinding("tp-input", "tp-input", "tp", "tp.bin", CompiledInputArtifactClass.TpFirmware)], "output.bin");

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.Equal(image, result.OutputBytes.ToArray());
        Assert.Equal(notices, result.Report.Issues.Count(static issue => issue.Code == FirmwareConfigMetadataReader.FallbackNoticeCode));
    }

    /// <summary>Several metadata projections of one artifact share a single fallback notice.</summary>
    [Fact]
    public void MetadataProjectionsRetainOneFallbackNotice()
    {
        FirmwareFamilyResolutionDefinition family = NvtEndFlagTestData.Family();
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = DeclaredMap(family);
        FirmwareMetadataStructure structure = family.GetStructuresForMap("map")[0];
        IcPhysicalMapCompilationContext context = IcMetadataTestEntries.Context(map.ImageMap, map.MemberId);
        MetadataPlanEntry Entry(string bindingId)
        {
            return IcMetadataTestEntries.Entry(bindingId, "reference-base", "reference-base", context, structure,
                IcMetadataTestEntries.Fields(["chip-count"]),
                [MetadataReferencePurpose.Inspection, MetadataReferencePurpose.Formatting]);
        }
        ResolvedMetadataPlan plan = new MetadataPlanDefinition([Entry("first"), Entry("second")],
                IcMetadataTestEntries.Source(context))
            .Resolve(new ResolutionToken("synthetic-fallback"));

        MetadataInspectionSnapshot result = FirmwareMetadataInspector.Inspect(plan,
            [new FirmwareArtifactPayload("reference-base", NvtEndFlagTestData.Image())]);

        Assert.Equal(2, result.Results.Count);
        Assert.Same(result.Results[0].Resolution, result.Results[1].Resolution);
        MetadataInspectionSnapshot next = FirmwareMetadataInspector.Inspect(plan,
            [new FirmwareArtifactPayload("reference-base", NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker))]);
        Assert.Empty(next.Notices);
        Assert.NotSame(result.Results[0].Resolution, next.Results[0].Resolution);
        CompositionIssue notice = Assert.Single(result.Notices);
        Assert.Equal(FirmwareConfigMetadataReader.FallbackNoticeCode, notice.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, notice.Severity);
        Assert.Equal("reference-base", notice.OperationId);
        Assert.Contains("0x2FFC", notice.Message, StringComparison.Ordinal);
        FormattedMetadataInspectionSnapshot formatted = FirmwareMetadataInspectionFormatter.Format(result);
        Assert.Equivalent(result.Notices, formatted.Notices, strict: true);
        var bin = FirmwareBinInspectionSnapshot.Create(result,
            [new FirmwareBinInspectionArtifact("reference-base", NvtEndFlagTestData.Image())]);
        Assert.Equivalent(formatted.Notices, bin.Notices, strict: true);
    }

    /// <summary>Every final validation that derives Backup authority refuses a fallback instead of moving write ranges.</summary>
    [Theory]
    [InlineData("version")]
    [InlineData("placement")]
    [InlineData("expected")]
    public async Task FinalOutputWriteObligationsRefuseFallback(string rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        CompiledValidationRequirement validation = rule switch
        {
            "version" => CompiledValidationRequirements.FirmwareConfigBackupVersion("version", "test.invalid", "test.mismatch", 0x27, 0),
            "placement" => CompiledValidationRequirements.FirmwareConfigBackupPlacementAuthority("placement", "test.placement", "test.inactive",
                "tp-input", new ByteRange(0x1000, 0x3000), 0x1000),
            _ => CompiledValidationRequirements.FirmwareConfigBackupExpectedAddress("expected", "test.expected", 0x3000),
        };
        byte[] image = NvtEndFlagTestData.Image();
        FakeArtifactReader reader = new(new Dictionary<string, byte[]> { ["tp"] = image });
        RecordingOutputWriter writer = new();
        CompositionRunService service = new(reader,
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddSeconds(1)]), writer);
        CompiledComposition composition = Composition([validation]);
        CompositionRunRequest request = new("fallback-write", composition,
            [new InputArtifactBinding("tp-input", "tp-input", "tp", "tp.bin", CompiledInputArtifactClass.TpFirmware)], "output.bin");

        RecordingOutputWriter controlWriter = new();
        FakeArtifactReader controlReader = new(new Dictionary<string, byte[]>
        {
            ["tp"] = NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker),
        });
        CompositionRunService control = new(controlReader,
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddSeconds(1)]), controlWriter);
        CompositionRunResult declared = Assert.IsType<CompositionRunResult>(await control.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));
        Assert.True(declared.Succeeded);
        Assert.True(controlWriter.WasCalled);
        Assert.True(declared.Report.Output.Committed);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, Resolution(), out FirmwareConfigMetadata metadata, out _));
        Assert.True(metadata.UsesNvtEndFlagFallback);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(result.Succeeded);
        Assert.False(writer.WasCalled);
        Assert.False(result.Report.Output.Committed);
        Assert.Contains(result.Report.Issues, static issue => issue.Code == FirmwareNvtEndFlag.FallbackWriteRefusalCode);
        Assert.Equal(new ByteRange(0, NvtEndFlagTestData.Capacity), Assert.Single(composition.Plan.OrderedOperations).TargetRange);
    }

    /// <summary>A declared postbuild Backup cannot grant write authority to a moved or ambiguous Reference.</summary>
    [Theory]
    [InlineData(0x6FFC, FirmwareNvtEndFlag.FallbackWriteRefusalCode)]
    [InlineData(0x1FFC, CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid)]
    public async Task DeclaredOutputStillRequiresAnAuthorizedReferenceBackup(int otherMarker, string expectedCode)
    {
        byte[] reference = NvtEndFlagTestData.Image();
        NvtEndFlagTestData.WriteBackup(reference, otherMarker);
        ByteRange touch = new(0x1000, 0x3000);
        CompositionPlan plan = new(ImageInitialization.Reference("output-image", "reference-base", reference.Length),
            [new AddressSpace("reference-base", reference.Length, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", reference.Length, AddressSpaceMutability.Mutable)],
            [CompositionOperation.RunExternalProcessor("postbuild", 1, "output-image", new ByteRange(0, reference.Length),
                new ExternalProcessorInvocation("postbuild", "tool", [touch], [touch]), OverlapPolicy.ReplaceExisting,
                "Restore the declared Backup while retaining the immutable Reference.")]);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("fallback", "1.0.0", "NT-SYNTHETIC", ExperienceIds.CtrlRamReplace,
                ExperienceIds.CtrlRamReplace, CompositionKind.Replace), "output.bin", IcNumberInputMode.SingleSelector,
            [CompiledValidationRequirements.FirmwareConfigBackupPlacementAuthority("placement",
                CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid,
                CompositionPlanningIssueCodes.ReplaceCtrlRamDynamicDiffDlmInactiveMutation, "reference-base", touch, 0x1000)],
            resolvedMapOverride: DeclaredMap(NvtEndFlagTestData.Family()));
        CompositionRunRequest request = new("reference-placement", composition,
            [new InputArtifactBinding("reference-base", "reference-base", "base", "base.bin", CompiledInputArtifactClass.ReferenceImage)],
            "output.bin", new IcNumberSelection(IcNumberInputMode.SingleSelector, ["single"]));
        RecordingOutputWriter writer = new();
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]> { ["base"] = reference }),
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddSeconds(1)]), writer,
            new CompositionRunServiceTests.FakeExternalProcessor(input =>
            {
                byte[] output = input.InputBytes.ToArray();
                NvtEndFlagTestData.WriteBackup(output, NvtEndFlagTestData.DeclaredMarker);
                return ExternalProcessorResult.Success(output, ByteDiff.FindChangedRanges(input.InputBytes.Span, output), []);
            }));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Equal(OperationRunStatus.Succeeded, Assert.Single(result.Report.Operations).Status);
        Assert.Equal(FirmwareNvtEndFlag.MarkerBytes,
            result.InspectionSnapshot!.OutputBytes.Span.Slice(NvtEndFlagTestData.DeclaredMarker, 4));
        ValidationRunSummary validation = Assert.Single(result.Report.Validations);
        Assert.Equal(ValidationRunStatus.Failed, validation.Status);
        Assert.Equal(expectedCode, validation.IssueCode);
        Assert.False(writer.WasCalled);
    }

    private static FirmwareNvtEndFlagResolution Resolution()
    {
        return NvtEndFlagTestData.Family().ResolveNvtEndFlag("map");
    }

    private static CompiledComposition Composition(IReadOnlyList<CompiledValidationRequirement>? validations = null)
    {
        FirmwareFamilyResolutionDefinition family = NvtEndFlagTestData.Family();
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = DeclaredMap(family);
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", NvtEndFlagTestData.Capacity, 0),
            [new AddressSpace("tp-input", NvtEndFlagTestData.Capacity, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", NvtEndFlagTestData.Capacity, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy-tp", 1, "tp-input", new ByteRange(0, NvtEndFlagTestData.Capacity),
                "output-image", new ByteRange(0, NvtEndFlagTestData.Capacity), OverlapPolicy.Reject, "Copy declared input bytes.")]);
        return CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("fallback", "1.0.0", "NT-SYNTHETIC", ExperienceIds.StandardMerge,
                ExperienceIds.StandardMerge, CompositionKind.Merge), "output.bin", validationRequirements: validations,
            nonReferenceArtifactClass: CompiledInputArtifactClass.TpFirmware, resolvedMapOverride: map);
    }

    private static FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap DeclaredMap(FirmwareFamilyResolutionDefinition family)
    {
        return family.ResolveMapWithinForProfile(new FirmwareMapResolutionInputs("NT-SYNTHETIC",
            ExperienceIds.StandardMerge, NvtEndFlagTestData.Capacity, null, []),
            new HashSet<string>(StringComparer.Ordinal) { "map" }, new HashSet<string>(StringComparer.Ordinal)).ResolvedMap
            ?? throw new InvalidOperationException("Synthetic declaration did not resolve.");
    }
}
