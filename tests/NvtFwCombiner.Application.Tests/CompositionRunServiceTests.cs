using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Tests standard merge preview/build run orchestration.</summary>
public sealed partial class CompositionRunServiceTests
{
    private static readonly DateTimeOffset FirstTimestamp = new(2026, 6, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondTimestamp = new(2026, 6, 28, 12, 0, 1, TimeSpan.Zero);
    private static readonly DateTimeOffset ThirdTimestamp = new(2026, 6, 28, 12, 0, 2, TimeSpan.Zero);
    private static readonly DateTimeOffset FourthTimestamp = new(2026, 6, 28, 12, 0, 3, TimeSpan.Zero);

    /// <summary>Conflicting bytes prevent publication and retain the canonical overlap even with an advisory.</summary>
    [Fact]
    public async Task ExclusiveMergeConflictRetainsTypedFailure()
    {
        FakeArtifactReader reader = new(new Dictionary<string, byte[]>
        {
            ["dp-artifact"] = [1, 2, 3, 4],
            ["tp-artifact"] = [5, 6, 7, 8],
        });
        FakeOutputWriter writer = new();
        CompositionRunService service = new(reader, new FakeClock([FirstTimestamp, SecondTimestamp]), writer);
        CompositionRunRequest source = CreateExclusiveMergeRequest();
        CompositionIssue warning = new("warning", "Input warning", severity: CompositionIssueSeverity.Warning);
        CompositionRunRequest request = new(source.RunId, source.CompiledComposition, source.ArtifactBindings.Values,
            source.OutputFileName, advisoryIssues: [warning]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(result.Succeeded);
        Assert.False(writer.WasCalled);
        Assert.Contains(warning, result.Report.Issues);
        CompositionIssue error = Assert.Single(result.Report.Issues, static issue => issue.Severity == CompositionIssueSeverity.Error);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, error.Code);
        Assert.Equal("merge", error.OperationId);
        ExclusiveMergeOverlapDiagnostic payload = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(error.ExclusiveMergeOverlap);
        Assert.Same(error, Assert.Single(result.Report.Operations[0].Issues!));
        Assert.Equal("output-image", payload.MessageArguments["targetSpaceId"]);
        Assert.Equal("1", payload.MessageArguments["totalRangeCount"]);
        Assert.Equal(new ByteRange(0, 4), Assert.Single(payload.Ranges).Range);
        Assert.Equal(["dp", "tp"], payload.Ranges[0].SlotIds);
    }

    /// <summary>An equal conflict builds the BIN, runs later operations, and preserves the issue throughout the report.</summary>
    [Fact]
    public async Task EqualExclusiveMergeBuildPreservesWarningAndReportJson()
    {
        FakeArtifactReader reader = new(new Dictionary<string, byte[]>
        {
            ["dp-artifact"] = [0, 2, 3, 4],
            ["tp-artifact"] = [0, 2, 3, 4],
        });
        FakeOutputWriter writer = new();
        CompositionRunService service = new(reader,
            new FakeClock([FirstTimestamp, SecondTimestamp, ThirdTimestamp, FourthTimestamp]), writer);
        CompositionRunRequest request = CreateExclusiveMergeRequest();

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));
        CompositionIssue issue = Assert.Single(result.Report.Issues);
        ExclusiveMergeOverlapDiagnostic overlap = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(issue.ExclusiveMergeOverlap);
        OperationRunSummary operation = result.Report.Operations[0];
        IReadOnlyList<CompositionIssue> operationIssues = Assert.IsType<IReadOnlyList<CompositionIssue>>(operation.Issues, exactMatch: false);
        using var json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.True(writer.WasCalled);
        Assert.True(result.Report.Output.Committed);
        Assert.NotNull(result.CommittedOutputId);
        Assert.Equal<byte>([0, 2, 3, 4, 0xFF, 0xFF, 7, 0xFF], result.OutputBytes.ToArray());
        Assert.Equal(result.OutputBytes.ToArray(), writer.OutputBytes);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeEqualValues, issue.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
        Assert.Equal("output-image", overlap.TargetSpaceId);
        Assert.Equal(new ByteRange(0, 4), Assert.Single(overlap.Ranges).Range);
        Assert.Equal(["dp", "tp"], overlap.Ranges[0].SlotIds);
        Assert.Equal("output-image", overlap.MessageArguments["targetSpaceId"]);
        Assert.Equal("1", overlap.MessageArguments["totalRangeCount"]);
        Assert.Equal("1", overlap.MessageArguments["reportedRangeCount"]);
        Assert.Equal("[0x0, 0x4): dp, tp", overlap.MessageArguments["ranges"]);
        Assert.Contains(overlap.MessageArguments["ranges"], issue.Message, StringComparison.Ordinal);
        Assert.Equal(OperationRunStatus.Succeeded, operation.Status);
        Assert.Same(issue, Assert.Single(operationIssues));
        Assert.Null(result.Report.Operations[1].Issues);
        Assert.Empty(issue.Arguments);
        string expectedIssueJson = JsonSerializer.Serialize(new
        {
            issue.Code,
            issue.Message,
            issue.Severity,
            issue.OperationId,
            issue.ExclusiveMergeOverlap,
            issue.MessageArguments,
        });
        Assert.Equal(expectedIssueJson, JsonSerializer.Serialize(json.RootElement.GetProperty("Issues")[0]));
        Assert.Equal(expectedIssueJson, JsonSerializer.Serialize(json.RootElement.GetProperty("Operations")[0].GetProperty("Issues")[0]));
    }

    /// <summary>Verifies synthetic standard merge preview returns output, hash, operations, and report metadata.</summary>
    [Fact]
    public async Task PreviewRunsSyntheticStandardMergeWithoutCommittingOutput()
    {
        CompositionRunService service = CreateService(out _);
        CompositionRunRequest request = CreateRequest();

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([1, 2, 3, 4, 9, 8, 7, 6], result.OutputBytes.ToArray());
        Assert.Null(result.CommittedOutputId);
        Assert.False(result.Report.Output.Committed);
        Assert.Equal("synthetic-standard-merge", result.Report.ProfileId);
        Assert.Equal("NT-SYNTHETIC", result.Report.IcId);
        Assert.Equal("standard-merge", result.Report.ExperienceId);
        Assert.Equal(FirstTimestamp, result.Report.StartedAtUtc);
        Assert.Equal(SecondTimestamp, result.Report.CompletedAtUtc);
        Assert.Equal(["copy-dp", "copy-tp"], result.Report.Operations.Select(operation => operation.OperationId));
        OperationRunSummary copyDp = result.Report.Operations[0];
        Assert.Equal("dp-input", copyDp.SourceSpaceId);
        Assert.Equal(new ByteRange(0, 4), copyDp.SourceRange);
        Assert.Equal("output-image", copyDp.TargetSpaceId);
        Assert.Equal(new ByteRange(0, 4), copyDp.TargetRange);
        Assert.Equal(OverlapPolicy.Reject, copyDp.OverlapPolicy);
        Assert.Null(copyDp.ProcessorId);
        Assert.Empty(copyDp.ProcessorAllowedWriteRanges);
        Assert.Equal("Copy synthetic DP input into the output DP range.", copyDp.Reason);
        Assert.Equal("built-in-profile", copyDp.Provenance.Kind);
        Assert.Null(copyDp.Provenance.SourceId);
        Assert.Equal(2, result.Report.Inputs.Count);
        Assert.Equal(2, result.Report.Mutations.Count);
        Assert.Empty(result.Report.OutputDifferences);
        Assert.Empty(result.Report.Issues);
    }

    /// <summary>Preview identity and report preserve the exact General admission snapshot.</summary>
    [Fact]
    public async Task ReportPreservesGeneralAdmissionObservationChanges()
    {
        CompositionRunService service = CreateService(out _);
        CompositionRunRequest request = CreateRequest();
        GeneralResourceLimits limits = new(
            maximumMappingCount: 1,
            maximumTotalWriteBytes: 4,
            maximumFileBytes: 8,
            maximumSafeMaterializationBytes: 8,
            [new GeneralSlotLengthLimits("source", 1, 8)]);
        var firstAdmission = new GeneralAuthoringAdmissionSummary(
            "trusted-parent",
            "saved-rule",
            limits,
            [new GeneralInputResource("source", 4)],
            [],
            []);
        var secondAdmission = new GeneralAuthoringAdmissionSummary(
            "trusted-parent",
            "saved-rule",
            limits,
            [new GeneralInputResource("source", 5)],
            [],
            []);

        CompositionRunResult first = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            WithGeneralAdmission(request, firstAdmission), build: false,
            CancellationToken.None));
        CompositionRunResult second = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            WithGeneralAdmission(request, secondAdmission), build: false,
            CancellationToken.None));

        Assert.Equal(
            4,
            Assert.Single(
                first.Report.GeneralAdmission!.InputResources).LengthBytes);
        Assert.Equal(
            5,
            Assert.Single(
                second.Report.GeneralAdmission!.InputResources).LengthBytes);
    }

    /// <summary>Verifies Build revalidates and commits the previewed synthetic standard merge output.</summary>
    [Fact]
    public async Task BuildRevalidatesAndCommitsSyntheticStandardMergeOutput()
    {
        CompositionRunService service = CreateService(out FakeOutputWriter writer);
        CompositionRunRequest request = CreateRequest();
        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));
        Assert.Equal(CompositionExecutionStatus.Succeeded, preview.Status);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: true,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal("committed:synthetic-standard-merge.bin", result.CommittedOutputId);
        Assert.True(result.Report.Output.Committed);
        Assert.Equal("synthetic-standard-merge.bin", writer.FileName);
        Assert.Equal([1, 2, 3, 4, 9, 8, 7, 6], writer.OutputBytes);
    }

    /// <summary>A TP maximum compatibility source reuses source-view snapshots through Preview and Build.</summary>
    [Fact]
    public async Task TpMaximumCompatibilityPreviewAndBuildUseAcceptedSourceView()
    {
        (CompositionRunService service, CompositionRunRequest request, FakeOutputWriter writer) =
            CreateTpMaximumRun(sourceLength: 0x1004);

        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));
        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: true,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, preview.Status);
        InputArtifactExecutionSnapshotSummary snapshot = Assert.IsType<InputArtifactExecutionSnapshotSummary>(
            Assert.Single(preview.Report.Inputs).ExecutionSnapshot);
        Assert.Equal(new ByteRange(0, 0x1000), snapshot.AcceptedRange);
        Assert.Equal(new ByteRange(0x1000, 4), snapshot.IgnoredTrailingRange);
        Assert.Equal(CompositionExecutionStatus.Succeeded, build.Status);
        Assert.True(writer.WasCalled);
        Assert.DoesNotContain(build.Report.Issues, issue => issue.Code == "input.artifact.read-failed");
    }

    /// <summary>TP maximum compatibility failures retain typed length issues instead of read failures.</summary>
    [Theory]
    [InlineData(0xFFF, CompositionIssueCodes.InputSourceViewIncomplete)]
    [InlineData(0x40001, CompositionIssueCodes.InputAddressSpaceLengthMismatch)]
    public async Task TpMaximumCompatibilityPreviewReportsTypedLengthIssue(
        int sourceLength,
        string expectedIssueCode)
    {
        (CompositionRunService service, CompositionRunRequest request, _) = CreateTpMaximumRun(sourceLength);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        CompositionIssue issue = Assert.Single(result.Report.Issues, issue => issue.Code == expectedIssueCode);
        if (expectedIssueCode == CompositionIssueCodes.InputSourceViewIncomplete)
        {
            InputDiagnosticSummary diagnostic = Assert.Single(result.Report.InputDiagnostics!);
            Assert.Equal(Array.FindIndex([.. result.Report.Issues], candidate => ReferenceEquals(candidate, issue)), diagnostic.IssueIndex);
            Assert.Equal("tp-input-slot", diagnostic.SlotId);
            Assert.Equal("tp-input", diagnostic.Evidence.AddressSpaceId);
            Assert.Equal(sourceLength, diagnostic.Evidence.ActualLength);
            Assert.Equal(0x1000, diagnostic.Evidence.RequiredEndExclusive);
            Assert.Equal(new ByteRange(0, 0x1000), diagnostic.Evidence.SourceRange);
            Assert.Null(diagnostic.Evidence.RepeatedByte);
        }
        else
        {
            Assert.Null(result.Report.InputDiagnostics);
        }
        Assert.DoesNotContain(result.Report.Issues, issue => issue.Code == "input.artifact.read-failed");
    }

    /// <summary>Verifies automatic build commits the exact output from one authoritative execution.</summary>
    [Fact]
    public async Task AutomaticBuildCommitsSyntheticStandardMergeOutputFromOneRun()
    {
        CompositionRunService service = CreateService(out FakeOutputWriter writer);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateRequest(),
            build: true,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal("committed:synthetic-standard-merge.bin", result.CommittedOutputId);
        Assert.True(result.Report.Output.Committed);
        Assert.Equal("synthetic-standard-merge.bin", writer.FileName);
        Assert.Equal([1, 2, 3, 4, 9, 8, 7, 6], writer.OutputBytes);
    }

    /// <summary>Verifies Build revalidates and commits without a preview token.</summary>
    [Fact]
    public async Task BuildWithoutPreviewTokenRevalidatesAndCommits()
    {
        CompositionRunService service = CreateService(out FakeOutputWriter writer);
        CompositionRunRequest request = CreateRequest();

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.True(writer.WasCalled);
        Assert.Equal("committed:synthetic-standard-merge.bin", result.CommittedOutputId);
    }

    /// <summary>Verifies approved numeric IC number selections can be bound to Replace run profiles.</summary>
    [Fact]
    public void NumericIcNumberSelectionIsAcceptedForReplaceRunProfile()
    {
        CompositionRunRequest request = CreateNumericReplaceRequest("2");

        Assert.Equal(IcNumberInputMode.NumericSelector, request.IcNumberSelection!.Mode);
        Assert.Equal("2", Assert.Single(request.IcNumberSelection.Parts));
    }

    private static CompositionRunRequest WithGeneralAdmission(
        CompositionRunRequest request,
        GeneralAuthoringAdmissionSummary admission)
    {
        return new CompositionRunRequest(
            request.RunId,
            request.CompiledComposition,
            request.ArtifactBindings.Values,
            request.OutputFileName,
            request.IcNumberSelection,
            request.IsOutputFileNameOverride,
            request.AbMergeTopologySelection,
            request.AdvisoryIssues,
            admission);
    }

    /// <summary>Verifies numeric IC number selections reject non-integer values before execution.</summary>
    [Fact]
    public void NumericIcNumberSelectionRejectsNonIntegerValue()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => CreateNumericReplaceRequest("cascade"));

        Assert.Contains("positive integer", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Verifies missing fixed standard merge input fails before output commit after preview gate passes.</summary>
    [Fact]
    public void MissingStandardMergeBindingFailsClosed()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => CreateRequest(
            [new InputArtifactBinding(
                "dp-input",
                "dp-input",
                "dp-artifact",
                "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary)]));

        Assert.Contains("exactly match", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Verifies reports use safe binding ids instead of host artifact locators.</summary>
    [Fact]
    public async Task PreviewReportKeepsHostPathsOutOfInputSummaries()
    {
        string hostLocator = @"C:\private\dp.bin";
        var reader = new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            [hostLocator] = [1, 2, 3, 4],
            ["tp-artifact"] = [9, 8, 7, 6],
        });
        var service = new CompositionRunService(
            reader,
            new FakeClock([FirstTimestamp, SecondTimestamp]));
        CompositionRunRequest request = CreateRequest(bindings:
        [
            new InputArtifactBinding(
                "dp-input", "dp-safe", hostLocator, "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
            new InputArtifactBinding(
                "tp-input", "tp-safe", "tp-artifact", "tp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
        ]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Contains(result.Report.Inputs, input => input.ArtifactId == "dp-safe");
        Assert.DoesNotContain(result.Report.Inputs, input => input.ArtifactId == hostLocator);
    }

    /// <summary>Verifies previews report actual input size while execution uses profile-declared padding.</summary>
    [Fact]
    public async Task PreviewPadsShortInputButReportsActualInputSize()
    {
        var reader = new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["padding-reference-artifact"] = [0, 0, 0, 0],
            ["short-artifact"] = [0x11, 0x22],
        });
        var service = new CompositionRunService(
            reader,
            new FakeClock([FirstTimestamp, SecondTimestamp]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreatePaddedInputRequest(inputPaddingByte: 0xFF, artifactId: "short-artifact"), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0x11, 0x22, 0xFF, 0xFF], result.OutputBytes.ToArray());
        InputArtifactSummary input = Assert.Single(
            result.Report.Inputs,
            static input => input.AddressSpaceId == "short-input");
        Assert.Equal(2, input.Size);
    }

    /// <summary>Verifies CtrlRAM replace previews truncate oversized inputs and report the prompt diagnostic.</summary>
    [Fact]
    public async Task PreviewTruncatesOversizedCtrlRamInputAndReportsIssue()
    {
        var reader = new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["reference-artifact"] = [0, 0, 0, 0],
            ["ctrlram-artifact"] = [0xAA, 0xBB, 0xCC, 0xDD],
        });
        var service = new CompositionRunService(
            reader,
            new FakeClock([FirstTimestamp, SecondTimestamp]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            CreateCtrlRamReplaceRequest(InputOversizePolicy.TruncateWithWarning, "ctrlram-artifact"), build: false,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0, 0xAA, 0xBB, 0], result.OutputBytes.ToArray());
        Assert.Contains(result.Report.Inputs, input => input.AddressSpaceId == "ctrlram-input" && input.Size == 4);
        CompositionIssue issue = Assert.Single(result.Report.Issues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceTruncated, issue.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
        Assert.Contains("from 4 to 2 bytes", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>Verifies previews use engine-initialized mutable buffers without artifact bindings.</summary>
    [Fact]
    public async Task PreviewUsesEngineInitializedMutableAddressSpace()
    {
        var reader = new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["v2-test-input-artifact"] = [0],
        });
        var service = new CompositionRunService(reader, new FakeClock([FirstTimestamp, SecondTimestamp]));
        CompositionRunRequest request = CreateScratchRequest();

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal([0, 3, 0, 0], result.OutputBytes.ToArray());
        Assert.Equal("v2-test-input", Assert.Single(result.Report.Inputs).AddressSpaceId);
    }

    /// <summary>Verifies artifact read failures are returned as structured run issues.</summary>
    [Fact]
    public async Task PreviewConvertsArtifactReadFailuresIntoRunIssues()
    {
        var service = new CompositionRunService(
            new FakeArtifactReader([]),
            new FakeClock([FirstTimestamp, SecondTimestamp]));
        CompositionRunRequest request = CreateRequest(bindings:
        [
            new InputArtifactBinding(
                "dp-input", "dp-safe", "missing-dp", "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
            new InputArtifactBinding(
                "tp-input", "tp-safe", "missing-tp", "tp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
        ]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Equal(2, result.Report.Issues.Count);
        Assert.All(result.Report.Issues, issue => Assert.Equal("input.artifact.read-failed", issue.Code));
        Assert.All(result.Report.Issues, issue => Assert.Equal(CompositionIssueSeverity.Error, issue.Severity));
    }

    /// <summary>One immutable artifact is read and hashed once while each address space keeps its own buffer.</summary>
    [Fact]
    public async Task PreviewSnapshotsSharedArtifactOncePerRun()
    {
        byte[] sharedBytes = [0x11, 0x22, 0x33, 0x44];
        var reader = new CountingArtifactReader(sharedBytes);
        var service = new CompositionRunService(
            reader,
            new FakeClock([FirstTimestamp, SecondTimestamp]));
        CompositionRunRequest request = CreateRequest(bindings:
        [
            new InputArtifactBinding(
                "dp-input", "dp-safe", "shared-artifact", "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
            new InputArtifactBinding(
                "tp-input", "tp-safe", "shared-artifact", "tp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
        ]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(1, reader.ReadCount);
        Assert.Equal([.. sharedBytes, .. sharedBytes], result.OutputBytes.ToArray());
        Assert.Equal(["dp-input", "tp-input"], result.Report.Inputs.Select(input => input.AddressSpaceId));
        string expectedHash = FileStamp.FromBytes(sharedBytes).Sha256;
        Assert.All(result.Report.Inputs, input => Assert.Equal(expectedHash, input.Sha256));
    }

    /// <summary>A failed shared artifact read is retried so each missing binding keeps its own issue.</summary>
    [Fact]
    public async Task PreviewDoesNotCacheSharedArtifactReadFailure()
    {
        var reader = new CountingArtifactReader(bytes: null);
        var service = new CompositionRunService(
            reader,
            new FakeClock([FirstTimestamp, SecondTimestamp]));
        CompositionRunRequest request = CreateRequest(bindings:
        [
            new InputArtifactBinding(
                "dp-input", "dp-safe", "missing-shared-artifact", "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
            new InputArtifactBinding(
                "tp-input", "tp-safe", "missing-shared-artifact", "tp-input.bin",
                CompiledInputArtifactClass.Auxiliary),
        ]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Equal(2, reader.ReadCount);
        Assert.Equal(2, result.Report.Issues.Count);
        Assert.All(result.Report.Issues, issue => Assert.Equal("input.artifact.read-failed", issue.Code));
    }

    /// <summary>Verifies Replace requests require IC number context before execution.</summary>
    [Fact]
    public void ReplaceRunRequestRequiresIcNumberSelection()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new CompositionRunRequest(
            "run-missing-ic",
            CreateDpReplaceCompiledComposition(),
            CreateDpReplaceBindings(),
            "synthetic-dp-replace.bin"));

        Assert.Contains("IC number selection", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Only a plain original filename can enter the binding alongside the artifact locator.</summary>
    [Theory]
    [InlineData("inputs/dp.bin")]
    [InlineData("dp\t1.bin")]
    public void InputBindingRejectsPathOrControlSyntax(string fileName)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new InputArtifactBinding("dp-input", "dp-input", "dp-artifact", fileName));

        Assert.Equal("value", error.ParamName);
        Assert.Equal(new ArgumentException(
            "Original file name must be a plain filename without path or control syntax.", error.ParamName).Message,
            error.Message);
    }

    /// <summary>Report construction independently rejects paths and control characters in the original name.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("inputs/dp.bin")]
    [InlineData(@"inputs\dp.bin")]
    [InlineData("C:dp.bin")]
    [InlineData("dp\t1.bin")]
    public void InputSummaryRejectsPathOrControlSyntax(string fileName)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new InputArtifactSummary("dp-input", "dp-artifact", 4, new string('a', 64), fileName));

        Assert.Equal("originalFileName", error.ParamName);
        Assert.Equal(new ArgumentException(
            "Original file name must be a plain filename without path or control syntax.", error.ParamName).Message,
            error.Message);
    }

    /// <summary>Report construction retains optional original names without normalizing them.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("input.BIN")]
    [InlineData("source with spaces.bin")]
    public void InputSummaryRetainsOptionalOriginalName(string? fileName)
    {
        InputArtifactSummary summary = new("dp-input", "dp-artifact", 4, new string('a', 64), fileName);

        Assert.Equal(fileName, summary.OriginalFileName);
    }

    /// <summary>Verifies output overrides are validated before a writer can see them.</summary>
    [Fact]
    public void RunRequestRejectsOutputFileNameWithPathSyntax()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => CreateRequest(outputFileName: @"..\escape.bin"));

        Assert.Equal(new ArgumentException("Output file name must be a plain filename without path syntax.",
            "outputFileName").Message, exception.Message);
    }

    /// <summary>Verification keeps the exact evidence class and does not create another policy state.</summary>
    [Theory]
    [InlineData(CapabilityEvidenceStatus.DirectGolden, false, "verified")]
    [InlineData(CapabilityEvidenceStatus.ApprovedAlias, false, "verified")]
    [InlineData(CapabilityEvidenceStatus.SyntheticOracle, false, "verified")]
    [InlineData(CapabilityEvidenceStatus.ContractOnly, true, "unverified")]
    [InlineData(CapabilityEvidenceStatus.Missing, true, "unverified")]
    public void VerificationIsDerivedFromTheExistingEvidenceClass(
        CapabilityEvidenceStatus evidence, bool unverified, string status)
    {
        var disclosure = new CapabilityWorkflowReadiness(true, true, evidence, "policy", "review");
        Assert.Equal(evidence, disclosure.EvidenceStatus);
        Assert.Equal(unverified, disclosure.IsUnverified);
        Assert.Equal(!unverified, disclosure.HasReviewedEvidence);
        Assert.Equal(status, CapabilityWorkflowReadinessProjector.GetVerificationStatus(evidence));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            CapabilityWorkflowReadinessProjector.IsUnverified((CapabilityEvidenceStatus)(-1)));
    }

    /// <summary>Policy disclosure cannot change complete output bytes, names, hashes, or commit behavior.</summary>
    [Theory]
    [InlineData(false, CapabilityEvidenceStatus.ContractOnly)]
    [InlineData(true, CapabilityEvidenceStatus.ContractOnly)]
    [InlineData(false, CapabilityEvidenceStatus.Missing)]
    [InlineData(true, CapabilityEvidenceStatus.Missing)]
    public async Task PreviewAndBuildKeepOutputIdentityWhenDisclosureIsCaptured(
        bool build, CapabilityEvidenceStatus evidence)
    {
        CompositionRunRequest baselineRequest = CreateRequest();
        CompositionRunRequest disclosedRequest = WithPolicyDisclosure(baselineRequest, evidence);
        CompositionRunService baselineService = CreateService(out FakeOutputWriter baselineWriter);
        CompositionRunService disclosedService = CreateService(out FakeOutputWriter disclosedWriter);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        CompositionRunResult baseline = Assert.IsType<CompositionRunResult>(await baselineService.PreviewOrBuildAsync(baselineRequest, build, cancellationToken));
        CompositionRunResult disclosed = Assert.IsType<CompositionRunResult>(await disclosedService.PreviewOrBuildAsync(disclosedRequest, build, cancellationToken));

        Assert.True(baseline.Succeeded);
        Assert.True(disclosed.Succeeded);
        Assert.Equal(baseline.OutputBytes.ToArray(), disclosed.OutputBytes.ToArray());
        Assert.Equal(baseline.Report.Output.FileName, disclosed.Report.Output.FileName);
        Assert.Equal(baseline.Report.Output.Size, disclosed.Report.Output.Size);
        Assert.Equal(baseline.Report.Output.Sha256, disclosed.Report.Output.Sha256);
        Assert.Equal(build, disclosed.Report.Output.Committed);
        Assert.Equal(baseline.CommittedOutputId, disclosed.CommittedOutputId);
        Assert.Equal(baselineWriter.FileName, disclosedWriter.FileName);
        Assert.Equal(baselineWriter.OutputBytes, disclosedWriter.OutputBytes);
        Assert.Null(baseline.Report.Capability);
        CapabilityRunSummary summary = Assert.IsType<CapabilityRunSummary>(disclosed.Report.Capability);
        Assert.Equal(disclosedRequest.ResolvedCapability!.Identity.RouteId, summary.RouteId);
        Assert.Equal(disclosedRequest.ResolvedCapability.CapabilityFingerprint, summary.CapabilityFingerprint);
        Assert.Equal(CapabilityPublicationStatus.Candidate, summary.Publication);
        Assert.Equal(evidence, summary.Evidence);
        Assert.Equal("unverified", summary.VerificationStatus);
    }

    /// <summary>Verifies run requests snapshot caller-provided binding collections.</summary>
    [Fact]
    public void RunRequestSnapshotsArtifactBindings()
    {
        List<InputArtifactBinding> bindings = [.. DefaultBindings()];

        CompositionRunRequest request = CreateRequest(bindings: bindings);
        bindings.Clear();

        Assert.Equal(2, request.ArtifactBindings.Count);
    }

}
