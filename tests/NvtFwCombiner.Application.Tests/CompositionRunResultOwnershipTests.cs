using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Application result publication ownership and full-output allocation tests.</summary>
public sealed class CompositionRunResultOwnershipTests
{
    private const int OutputByteCount = 4 * 1024 * 1024;
    private static readonly DateTimeOffset StartedAtUtc = new(2026, 7, 18, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Published run evidence cannot be changed after its one construction boundary.</summary>
    [Fact]
    public void PublishedEvidenceHasNoSetter()
    {
        Assert.Empty(typeof(CompositionRunResult).GetConstructors());
        string[] evidenceProperties =
        [
            nameof(CompositionRunResult.Report),
            nameof(CompositionRunResult.AcceptedGeneralMappingDraft),
            nameof(CompositionRunResult.ResolvedCapability),
            nameof(CompositionRunResult.DeliveryArtifacts),
            nameof(CompositionRunResult.IsDeliveryComplete),
            nameof(CompositionRunResult.DeliveryFailureMessage),
        ];

        foreach (string propertyName in evidenceProperties)
        {
            Assert.Null(typeof(CompositionRunResult).GetProperty(propertyName)!.SetMethod);
        }
    }

    /// <summary>Publishing the Domain result detaches the bytes from the writer's buffer.</summary>
    [Fact]
    public void PublishedOutputSurvivesSourceBufferReuse()
    {
        byte[] buffer = [0xAB, 0xCD];
        var published = CompositionExecutionResult.Succeeded(buffer, []);
        Array.Clear(buffer);
        Assert.Equal([0xAB, 0xCD], published.OutputBytes.ToArray());
    }

    /// <summary>Application publication retains the Domain-owned immutable output without a second full copy.</summary>
    [Fact]
    public async Task PreviewPublishesOneImmutableLargeOutput()
    {
        _ = await PreviewAsync(outputByteCount: 1);
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["ownership-input-artifact"] = [0],
            }),
            new FakeClock([StartedAtUtc, StartedAtUtc.AddSeconds(1)]));
        CompositionRunRequest request = CreateRequest(OutputByteCount);

        long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: false,
            TestContext.Current.CancellationToken));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"RUN_RESULT_OWNERSHIP outputBytes={OutputByteCount} allocated={allocated}");
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(OutputByteCount, result.OutputBytes.Length);
        Assert.Equal(0x5A, result.OutputBytes.Span[0]);
        Assert.Equal(0xFF, result.OutputBytes.Span[^1]);
        Assert.InRange(allocated, 0, OutputByteCount + (64 * 1024));
    }

    /// <summary>Each execution allocates the output and one before snapshot, preserving earlier results and accepted inputs.</summary>
    [Fact]
    public async Task PreviewAndBuildReuseAcceptedBytesAndKeepIndependentOutputs()
    {
        ByteRange range = new(0, OutputByteCount);
        CompositionPlan plan = new(
            ImageInitialization.Blank("output-image", OutputByteCount, 0),
            [
                new AddressSpace("source", OutputByteCount, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", OutputByteCount, AddressSpaceMutability.Mutable),
            ],
            [CompositionOperation.CopyRange("copy", 10, "source", range, "output-image", range,
                OverlapPolicy.Reject, "Copy the complete accepted input.")]);
        CompiledComposition compiled = CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("ownership", "1.0.0", "NT-SYNTHETIC",
                ExperienceIds.GeneralMerge, ExperienceIds.GeneralMerge, CompositionKind.Merge),
            "ownership.bin", nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        CompositionRunRequestV2TestSupport.RecordingOutputWriter writer = new();
        CompositionRunService service = new(
            new FakeClock([StartedAtUtc, StartedAtUtc.AddSeconds(1), StartedAtUtc.AddSeconds(2), StartedAtUtc.AddSeconds(3)]),
            processor: null, destination: new CompositionExecutionDestination(writer, null));
        byte[] source = new byte[OutputByteCount];
        FileStamp blank = FileStamp.FromBytes(source);
        Array.Fill(source, (byte)0x5A);
        SelectedFileContentInspection first = new(FileStamp.FromBytes(source), acceptedBytes: source);
        CompositionRunResult preview = await RunAsync(first, build: false);
        Array.Fill(source, (byte)0xA5);
        Assert.Equal(first.FileStamp, FileStamp.FromBytes(first.AcceptedBytes!.Value.Span));
        SelectedFileContentInspection second = new(FileStamp.FromBytes(source), acceptedBytes: source);
        CompositionRunResult build = await RunAsync(second, build: true);

        Assert.True(writer.WasCalled);
        Assert.Equal(source, build.OutputBytes.ToArray());
        Array.Fill(source, (byte)0x5A);
        Assert.Equal(source, preview.OutputBytes.ToArray());
        Assert.Equal(source, first.AcceptedBytes!.Value.ToArray());
        Assert.Equal(second.FileStamp, FileStamp.FromBytes(second.AcceptedBytes!.Value.Span));

        async Task<CompositionRunResult> RunAsync(SelectedFileContentInspection capture, bool build)
        {
            InputArtifactBinding binding = new("source", "source", "source.bin", "source.bin",
                CompiledInputArtifactClass.Auxiliary, capture.FileStamp)
            {
                Capture = capture,
            };
            CompositionRunRequest request = new("ownership", compiled, [binding], "ownership.bin");
            long start = GC.GetAllocatedBytesForCurrentThread();
            ValueTask<CompositionRunOutcome> run = service.PreviewOrBuildAsync(request, build, TestContext.Current.CancellationToken);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - start;

            Assert.True(run.IsCompletedSuccessfully);
            TestContext.Current.TestOutputHelper?.WriteLine($"build={build} bytes={OutputByteCount} allocated={allocated}");
            CompositionRunResult result = Assert.IsType<CompositionRunResult>(await run);
            Assert.True(result.Succeeded);
            Assert.InRange(allocated, 0L, (2L * OutputByteCount) + (OutputByteCount / 2));
            Assert.Equal(capture.FileStamp.Sha256, result.OutputSha256);
            MutationRunSummary mutation = Assert.Single(result.Report.Mutations);
            Assert.Equal(range, mutation.TargetRange);
            Assert.Equal(range.Length, mutation.ChangedByteCount);
            Assert.Equal(blank.Sha256, mutation.BeforeSha256);
            Assert.Equal(capture.FileStamp.Sha256, mutation.AfterSha256);
            return result;
        }
    }

    private static ValueTask<CompositionRunOutcome> PreviewAsync(int outputByteCount)
    {
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["ownership-input-artifact"] = [0],
            }),
            new FakeClock([StartedAtUtc, StartedAtUtc.AddSeconds(1)]));
        return service.PreviewOrBuildAsync(CreateRequest(outputByteCount), build: false, CancellationToken.None);
    }

    private static CompositionRunRequest CreateRequest(int outputByteCount)
    {
        var plan = new CompositionPlan(
            ImageInitialization.Blank("output-image", outputByteCount, 0xFF),
            [
                new AddressSpace("ownership-input", 1, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", outputByteCount, AddressSpaceMutability.Mutable),
            ],
            [
                CompositionOperation.FillRange(
                    "fill-first-byte",
                    10,
                    "output-image",
                    new ByteRange(0, 1),
                    0x5A,
                    OverlapPolicy.Reject,
                    "Create a deterministic non-empty mutation."),
            ]);
        CompiledComposition compiled = CompiledCompositionTestFactory.Create(
            plan,
            new TestCompiledCompositionIdentity(
                "run-result-ownership",
                "1.0.0",
                "NT-SYNTHETIC",
                "customized-merge",
                "customized-merge",
                CompositionKind.Merge),
            "run-result-ownership.bin",
            null,
            nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        return new CompositionRunRequest(
            "run-result-ownership",
            compiled,
            [new InputArtifactBinding(
                "ownership-input",
                "ownership-input",
                "ownership-input-artifact",
                "ownership-input.bin",
                CompiledInputArtifactClass.Auxiliary)],
            "run-result-ownership.bin");
    }
}
