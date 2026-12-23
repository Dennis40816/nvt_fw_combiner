using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Contracts.Reports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionRunServiceTests
{
    /// <summary>Verifies preview runs external processor operations through the application port.</summary>
    [Fact]
    public async Task PreviewRunsExternalProcessorOperationThroughPort()
    {
        var protocolPlan = new ExternalProcessorProtocolPlan(
            "synthetic-protocol-v1",
            "firmware.bin",
            [
                new ExternalProcessorProtocolCommand(
                    "crc",
                    ["CRC_Enable", ExternalProcessorProtocolArgumentTokens.TargetFile],
                    [],
                    retainShortOutputTail: false),
            ]);
        var processor = new FakeExternalProcessor(request =>
        {
            Assert.Equal("run-external.run-crc", request.RunId);
            Assert.Equal("processor-v1", request.ProcessorId);
            Assert.Equal("tool-v1", request.ToolBindingId);
            Assert.Equal([new ByteRange(1, 1)], request.AllowedWriteRanges);
            Assert.Same(protocolPlan, request.ProtocolPlan);
            byte[] output = request.InputBytes.ToArray();
            output[1] = 0x7E;
            return ExternalProcessorResult.Success(
                output,
                [new ByteRange(1, 1)],
                [
                    new ExternalProcessInvocation(
                        "C:\\tools\\Combiner.exe",
                        "C:\\staging\\run-external.run-crc",
                        ["CRC_Enable", "C:\\staging\\run-external.run-crc\\output\\firmware.bin"]),
                ]);
        });
        var service = new CompositionRunService(
            CreateExternalProcessorArtifactReader(),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateExternalProcessorRequest(protocolPlan), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0, 0x7E, 0, 0], result.OutputBytes.ToArray());
        Assert.Equal(1, processor.CallCount);
        MutationRunSummary mutation = Assert.Single(result.Report.Mutations);
        Assert.Equal(CompositionOperationKind.RunExternalProcessor, mutation.Kind);
        Assert.Equal(1, mutation.ChangedByteCount);
        OperationRunSummary operation = Assert.Single(result.Report.Operations);
        Assert.Equal("processor-v1", operation.ProcessorId);
        Assert.Equal("tool-v1", operation.ToolBindingId);
        Assert.Equal([new ByteRange(0, 4)], operation.ProcessorAllowedReadRanges);
        Assert.Equal([new ByteRange(1, 1)], operation.ProcessorAllowedWriteRanges);
        Assert.Equal("run synthetic external processor", operation.Reason);
        ExternalProcessInvocation executedCommand = Assert.Single(operation.ExecutedCommands);
        Assert.Equal("C:\\tools\\Combiner.exe", executedCommand.ExecutablePath);
        Assert.Equal("C:\\staging\\run-external.run-crc", executedCommand.WorkingDirectory);
        Assert.Equal(
            ["CRC_Enable", "C:\\staging\\run-external.run-crc\\output\\firmware.bin"],
            executedCommand.Arguments);
    }

    /// <summary>Verifies Build rechecks the new image and cannot publish when postbuild output drifts after preview.</summary>
    [Fact]
    public async Task FirmwareConfigBackupFinalOutputValidationBlocksBuildAfterApprovedPreviewOutputDrift()
    {
        const int backupStart = 4;
        const int markerStart = 0x1000;
        int invocation = 0;
        var processor = new FakeExternalProcessor(request =>
        {
            byte[] output = request.InputBytes.ToArray();
            output[markerStart] = 0x00;
            output[markerStart + 1] = (byte)'N';
            output[markerStart + 2] = (byte)'V';
            output[markerStart + 3] = (byte)'T';
            bool preview = invocation++ == 0;
            output[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = preview ? (byte)0x27 : (byte)0x26;
            output[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = preview ? (byte)0xD8 : (byte)0xD9;
            output[backupStart + FirmwareConfigLayout.FirmwareSubVersionOffset] = 0x04;
            return ExternalProcessorResult.Success(
                output,
                [new ByteRange(0, output.Length)],
                [
                    new ExternalProcessInvocation(
                        "C:\\tools\\Combiner.exe",
                        "C:\\staging\\run-fwconfig-preview-build-drift",
                        ["CRC_Enable"]),
                ]);
        });
        var writer = new FakeOutputWriter();
        var service = new CompositionRunService(
            CreateFirmwareConfigBackupArtifactReader(),
            new FakeClock([FirstTimestamp, SecondTimestamp, ThirdTimestamp, FourthTimestamp]),
            writer,
            processor);
        CompositionRunRequest request = CreateFirmwareConfigBackupValidationRequest();

        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));
        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: true,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, preview.Status);
        IReadOnlyList<OutputDifferenceSummary> fragments = preview.Report.OutputDifferences;
        Assert.All(fragments, row =>
        {
            Assert.Equal(OutputDifferenceClassifications.PostbuildCrcHeader, row.Classification);
            Assert.NotNull(row.Semantic);
        });
        Assert.NotSame(fragments[0].Semantic, fragments[^1].Semantic);
        Assert.Equal(CompositionExecutionStatus.Failed, build.Status);
        Assert.Empty(build.OutputBytes.ToArray());
        Assert.Null(build.CommittedOutputId);
        Assert.False(writer.WasCalled);
        Assert.Equal(0x1100L, build.Report.Output.Size);
        Assert.NotNull(build.InspectionSnapshot);
        Assert.Equal(build.Report.Output.Sha256, build.InspectionSnapshot.OutputSha256);
        Assert.Equal("replace.ctrlram.fw-version-output-mismatch", Assert.Single(build.Report.Issues).Code);
        Assert.Equal(ValidationRunStatus.Failed, Assert.Single(build.Report.Validations).Status);
        OperationRunSummary operation = Assert.Single(build.Report.Operations);
        Assert.Equal(OperationRunStatus.Succeeded, operation.Status);
        _ = Assert.Single(operation.ExecutedCommands);
        Assert.Equal(2, processor.CallCount);
    }

    /// <summary>Verifies final-output validation fails closed when the completed image has no canonical NVT marker.</summary>
    [Fact]
    public async Task FirmwareConfigBackupFinalOutputValidationRejectsMissingNvtMarker()
    {
        var processor = new FakeExternalProcessor(request =>
            ExternalProcessorResult.Success(request.InputBytes, [], []));
        var service = new CompositionRunService(
            CreateFirmwareConfigBackupArtifactReader(),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateFirmwareConfigBackupValidationRequest(), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Equal("replace.ctrlram.fw-version-output-invalid", Assert.Single(result.Report.Issues).Code);
        ValidationRunSummary validation = Assert.Single(result.Report.Validations);
        Assert.Equal(ValidationRunStatus.Failed, validation.Status);
        Assert.Equal("replace.ctrlram.fw-version-output-invalid", validation.IssueCode);
    }

    /// <summary>Verifies automatic Build never commits bytes rejected by final-output validation.</summary>
    [Fact]
    public async Task AutomaticBuildDoesNotCommitOutputThatFailsFinalValidation()
    {
        var processor = new FakeExternalProcessor(request =>
            ExternalProcessorResult.Success(request.InputBytes, [], []));
        var writer = new FakeOutputWriter();
        var service = new CompositionRunService(
            CreateFirmwareConfigBackupArtifactReader(),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            writer,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateFirmwareConfigBackupValidationRequest(),
            build: true,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Null(result.CommittedOutputId);
        Assert.False(writer.WasCalled);
        Assert.Equal("replace.ctrlram.fw-version-output-invalid", Assert.Single(result.Report.Issues).Code);
        Assert.Equal(ValidationRunStatus.Failed, Assert.Single(result.Report.Validations).Status);
    }

    /// <summary>Verifies final-output validation is skipped when the processor does not produce an image.</summary>
    [Fact]
    public async Task FirmwareConfigBackupFinalOutputValidationIsSkippedAfterProcessorFailure()
    {
        var processor = new FakeExternalProcessor(_ => ExternalProcessorResult.Failed([
            new CompositionIssue("external-tool.process.failed", "synthetic Combiner failure", "postbuild"),
        ]));
        var service = new CompositionRunService(
            CreateFirmwareConfigBackupArtifactReader(),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateFirmwareConfigBackupValidationRequest(), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Equal("external-tool.process.failed", Assert.Single(result.Report.Issues).Code);
        ValidationRunSummary validation = Assert.Single(result.Report.Validations);
        Assert.Equal(ValidationRunStatus.Skipped, validation.Status);
        Assert.Equal("replace.ctrlram.fw-version-output-mismatch", validation.IssueCode);
    }

    /// <summary>Verifies external processor requests receive staged source bytes without pre-writing the work image.</summary>
    [Fact]
    public async Task PreviewPassesExternalProcessorStagedSources()
    {
        var processor = new FakeExternalProcessor(request =>
        {
            Assert.Equal([0x10, 0x20, 0x30, 0x40], request.InputBytes.ToArray());
            ExternalProcessorStagedSource stagedSource = Assert.Single(request.StagedSources);
            Assert.Equal(new ByteRange(1, 2), stagedSource.FirmwareRange);
            Assert.Equal([0xAA, 0xBB], stagedSource.Bytes.ToArray());
            byte[] output = request.InputBytes.ToArray();
            stagedSource.Bytes.CopyTo(output.AsMemory((int)stagedSource.FirmwareRange.Start));
            return ExternalProcessorResult.Success(output, [stagedSource.FirmwareRange], []);
        });
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["reference-artifact"] = [0x10, 0x20, 0x30, 0x40],
                ["ctrlram-artifact"] = [0xAA, 0xBB, 0xCC],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateStagedSourceExternalProcessorRequest(), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0x10, 0xAA, 0xBB, 0x40], result.OutputBytes.ToArray());
        Assert.Contains(result.Report.Issues, issue => issue.Code == CompositionIssueCodes.InputAddressSpaceTruncated);
    }

    /// <summary>Verifies Replace reports classify final output differences against reference base and postbuild write ranges.</summary>
    [Fact]
    public async Task ReplaceReportClassifiesOutputDifferences()
    {
        var processor = new FakeExternalProcessor(request =>
        {
            byte[] output = request.InputBytes.ToArray();
            ExternalProcessorStagedSource stagedSource = Assert.Single(request.StagedSources);
            stagedSource.Bytes.CopyTo(output.AsMemory((int)stagedSource.FirmwareRange.Start));
            output[3] = 0x7E;
            return ExternalProcessorResult.Success(
                output,
                [stagedSource.FirmwareRange, new ByteRange(3, 1)], []);
        });
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["reference-artifact"] = [0x10, 0x20, 0x30, 0x40],
                ["ctrlram-artifact"] = [0xAA, 0xBB],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateStagedSourceExternalProcessorRequest(
                stagedSourceSpaceId: "replace-ctrlram-nf-master",
                writeRangeSections: [
                    new ExternalProcessorWriteRangeSection(PostbuildWriteSectionIds.FlashHeaderCrc, new ByteRange(3, 1)),
                ]), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(2, result.Report.OutputDifferences.Count);
        OutputDifferenceSummary replacement = result.Report.OutputDifferences[0];
        Assert.Equal(new ByteRange(1, 2), replacement.Range);
        Assert.True(replacement.IsAccepted);
        Assert.Equal(OutputDifferenceClassifications.DeclaredReplacement, replacement.Classification);
        Assert.Equal("NF CtrlRAM (Master)", replacement.SectionLabel);
        Assert.Contains("staged replacement source", replacement.Explanation, StringComparison.Ordinal);
        Assert.Equal("2030", replacement.BeforeHexPreview);
        Assert.Equal("aabb", replacement.AfterHexPreview);
        Assert.Equal(2, replacement.HexPreviewByteCount);
        Assert.True(replacement.IsHexPreviewComplete);
        Assert.Null(replacement.Replay);
        OutputDifferenceSemantic replacementSemantic = Assert.IsType<OutputDifferenceSemantic>(replacement.Semantic);
        Assert.Equal(OutputDifferenceSemanticCategoryIds.CtrlRam, replacementSemantic.CategoryId);
        Assert.Equal(PostbuildWriteSectionIds.CtrlRamReplacement, replacementSemantic.SubjectId);
        Assert.Equal("NF CtrlRAM (Master)", replacementSemantic.SubjectLabel);
        OutputDifferenceSummary crcHeader = result.Report.OutputDifferences[1];
        Assert.Equal(new ByteRange(3, 1), crcHeader.Range);
        Assert.True(crcHeader.IsAccepted);
        Assert.Equal(OutputDifferenceClassifications.PostbuildCrcHeader, crcHeader.Classification);
        Assert.Equal("TP flash header / CRC fields", crcHeader.SectionLabel);
        Assert.Contains("approved TP flash header / CRC fields postbuild", crcHeader.Explanation, StringComparison.Ordinal);
        Assert.Equal("40", crcHeader.BeforeHexPreview);
        Assert.Equal("7e", crcHeader.AfterHexPreview);
        Assert.Equal(1, crcHeader.HexPreviewByteCount);
        Assert.True(crcHeader.IsHexPreviewComplete);
        Assert.Null(crcHeader.Replay);
        Assert.DoesNotContain(result.Report.Issues, issue => issue.Code == ReportIssueCodes.UnexpectedOutputDifference);
    }

    /// <summary>Changes in a preserved prefix and outside any mapping need separate review evidence.</summary>
    [Fact]
    public void UnexpectedChangesKeepSeparateSemantics()
    {
        byte[] reference = new byte[4];
        List<OutputDifferenceSummary> rows = CompositionRunService.CreateOutputDifferences(
            CreateNumericReplaceRequest("2"), new Dictionary<string, byte[]> { ["reference-base"] = reference },
            reference, new byte[] { 0xAB, 0, 0xAB, 0 });

        Assert.Equal([new ByteRange(0, 1), new ByteRange(2, 1)], rows.Select(row => row.Range));
        string hash = FileStamp.FromBytes([0xAB]).Sha256;
        Assert.All(rows, row =>
        {
            Assert.Equal("ab", row.AfterHexPreview);
            Assert.Equal(hash, row.AfterSha256);
            Assert.Equal(OutputDifferenceClassifications.Unexpected, row.Classification);
            Assert.False(row.IsAccepted);
            Assert.Equal("unexpected-range", row.Semantic?.SubjectId);
        });
        Assert.NotSame(rows[0].Semantic, rows[1].Semantic);
    }

    /// <summary>Explicit Replace mappings remain payload evidence when a final processor has broader write authority.</summary>
    [Fact]
    public async Task ReplaceReportPrefersDeclaredMappingOverOverlappingProcessorAuthority()
    {
        var processor = new FakeExternalProcessor(request =>
        {
            byte[] output = request.InputBytes.ToArray();
            output[3] = 0x7E;
            return ExternalProcessorResult.Success(output, [new ByteRange(3, 1)], []);
        });
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["reference-artifact"] = [0x10, 0x20, 0x30, 0x40],
                ["ctrlram-artifact"] = [0xAA, 0xBB],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateMappedExternalProcessorRequest(), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0x10, 0xAA, 0xBB, 0x7E], result.OutputBytes.ToArray());
        Assert.Collection(
            result.Report.OutputDifferences,
            replacement =>
            {
                Assert.Equal(new ByteRange(1, 2), replacement.Range);
                Assert.Equal(OutputDifferenceClassifications.DeclaredReplacement, replacement.Classification);
                Assert.Equal("replace-ctrlram", replacement.Evidence);
            },
            crcHeader =>
            {
                Assert.Equal(new ByteRange(3, 1), crcHeader.Range);
                Assert.Equal(OutputDifferenceClassifications.PostbuildCrcHeader, crcHeader.Classification);
                Assert.Equal("run-postbuild: processor-v1", crcHeader.Evidence);
            });
    }

    /// <summary>Verifies Replace differences use only the selected output clone and output-target operations.</summary>
    [Fact]
    public async Task ReplaceReportIgnoresNonOutputReferenceInitializerAndMutations()
    {
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["output-reference-artifact"] = [0x10, 0x20, 0x30, 0x40],
                ["scratch-reference-artifact"] = [0xA0, 0xB0, 0xC0, 0xD0],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateMultiReferenceReplaceRequest(), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0x10, 0x99, 0x30, 0x40], result.OutputBytes.ToArray());
        Assert.Equal(["output-image", "scratch"], result.Report.Mutations.Select(item => item.TargetSpaceId));
        OutputDifferenceSummary difference = Assert.Single(result.Report.OutputDifferences);
        Assert.Equal(new ByteRange(1, 1), difference.Range);
        Assert.Equal("20", difference.BeforeHexPreview);
        Assert.Equal("99", difference.AfterHexPreview);
        Assert.Equal(OutputDifferenceClassifications.DeclaredReplacement, difference.Classification);
        Assert.Equal("fill-output", difference.Evidence);
        Assert.DoesNotContain(result.Report.Issues, issue => issue.Code == ReportIssueCodes.UnexpectedOutputDifference);
    }

    /// <summary>Verifies compilation identity includes staged source-to-firmware mapping details.</summary>
    [Fact]
    public async Task CompilationFingerprintChangesWhenStagedSourceBindingChanges()
    {
        var processor = new FakeExternalProcessor(request =>
            ExternalProcessorResult.Success(request.InputBytes, [], []));
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["reference-artifact"] = [0x10, 0x20, 0x30, 0x40],
                ["ctrlram-artifact"] = [0xAA, 0xBB],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp, ThirdTimestamp, FourthTimestamp]),
            null,
            processor);

        CompositionRunResult first = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateStagedSourceExternalProcessorRequest(new ByteRange(1, 2)), build: false,
            CancellationToken.None));
        CompositionRunResult second = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateStagedSourceExternalProcessorRequest(new ByteRange(2, 2)), build: false,
            CancellationToken.None));

        Assert.Equal(first.OutputBytes.ToArray(), second.OutputBytes.ToArray());
        Assert.NotEqual(first.Report.CompilationFingerprint, second.Report.CompilationFingerprint);
    }

    /// <summary>Verifies compilation identity binds semantic sections used to explain postbuild writes.</summary>
    [Fact]
    public async Task CompilationFingerprintChangesWhenWriteSectionProvenanceChanges()
    {
        var processor = new FakeExternalProcessor(request =>
            ExternalProcessorResult.Success(request.InputBytes, [], []));
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["reference-artifact"] = [0x10, 0x20, 0x30, 0x40],
                ["ctrlram-artifact"] = [0xAA, 0xBB],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp, ThirdTimestamp, FourthTimestamp]),
            null,
            processor);

        CompositionRunResult first = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateStagedSourceExternalProcessorRequest(
                writeRangeSections:
                [new ExternalProcessorWriteRangeSection("header-a", new ByteRange(0, 2), new ByteRange(0, 2))]), build: false,
            CancellationToken.None));
        CompositionRunResult second = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateStagedSourceExternalProcessorRequest(
                writeRangeSections:
                [new ExternalProcessorWriteRangeSection("header-b", new ByteRange(0, 2), new ByteRange(2, 2))]), build: false,
            CancellationToken.None));

        Assert.Equal(first.OutputBytes.ToArray(), second.OutputBytes.ToArray());
        Assert.NotEqual(first.Report.CompilationFingerprint, second.Report.CompilationFingerprint);
    }

    /// <summary>A later processor failure preserves completed copy status and skips the following copy.</summary>
    [Fact]
    public async Task PreviewReportsCompletedCopyAsSucceededWhenLaterProcessorFails()
    {
        CompositionRunRequest original = CreateExternalProcessorRequest();
        CompositionPlan originalPlan = original.CompiledComposition.Plan;
        CompositionPlan plan = new(
            originalPlan.OutputInitialization,
            originalPlan.AddressSpaces,
            [
                CompositionOperation.CopyRange(
                    "copy-before", 0, "external-input", new ByteRange(0, 1),
                    "output-image", new ByteRange(0, 1), OverlapPolicy.Reject, "Copy before the processor."),
                .. originalPlan.OrderedOperations,
                CompositionOperation.CopyRange(
                    "copy-after", 20, "external-input", new ByteRange(0, 1),
                    "output-image", new ByteRange(2, 1), OverlapPolicy.Reject, "Copy after the processor."),
            ]);
        CompositionRunRequest request = new(
            original.RunId,
            CompiledComposition.CreateV2RuntimeExecutable(plan, original.CompiledComposition.V2Details),
            original.ArtifactBindings.Values,
            original.OutputFileName);
        FakeExternalProcessor processor = new(processorRequest =>
        {
            Assert.Equal([0xA5, 0, 0, 0], processorRequest.InputBytes.ToArray());
            return ExternalProcessorResult.Failed(
                [new CompositionIssue("external-tool.process.failed", "Synthetic processor failure.", "run-crc")],
                [new ExternalProcessInvocation("C:\\tools\\Combiner.exe", "C:\\staging\\run-external.run-crc", ["CRC_Enable"])]);
        });
        CompositionRunService service = new(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["external-input-artifact"] = [0xA5],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Equal("external-tool.process.failed", Assert.Single(result.Report.Issues).Code);
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(OperationRunStatus.Failed, result.Report.Operations[1].Status);
        Assert.Equal(OperationRunStatus.Skipped, result.Report.Operations[2].Status);
        Assert.Equal(OperationRunStatus.Succeeded, result.Report.Operations[0].Status);
    }

    /// <summary>Verifies external processor failures are returned as structured run issues.</summary>
    [Fact]
    public async Task PreviewPropagatesExternalProcessorFailure()
    {
        var processor = new FakeExternalProcessor(_ => ExternalProcessorResult.Failed(
            [
                new CompositionIssue("external-tool.process.failed", "fake processor failed", "run-crc"),
            ],
            [
                new ExternalProcessInvocation(
                    "C:\\tools\\Combiner.exe",
                    "C:\\staging\\run-external.run-crc",
                    ["CRC_Enable", "C:\\staging\\run-external.run-crc\\output\\firmware.bin"]),
            ]));
        var service = new CompositionRunService(
            CreateExternalProcessorArtifactReader(),
            new FakeClock([FirstTimestamp, SecondTimestamp]),
            null,
            processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateExternalProcessorRequest(), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        CompositionIssue issue = Assert.Single(result.Report.Issues);
        Assert.Equal("external-tool.process.failed", issue.Code);
        OperationRunSummary operation = Assert.Single(result.Report.Operations);
        Assert.Equal(OperationRunStatus.Failed, operation.Status);
        _ = Assert.Single(operation.ExecutedCommands);
        Assert.Empty(result.OutputBytes.ToArray());
    }

}
