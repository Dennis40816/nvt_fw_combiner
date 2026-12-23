using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionRunServiceTests
{
    /// <summary>A cached shared artifact cannot bypass the later binding's accepted length or hash.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BuildValidatesEverySharedArtifactBindingStamp(bool sameLength)
    {
        byte[] sharedBytes = [0x11, 0x22, 0x33, 0x44];
        var accepted = FileStamp.FromBytes(sharedBytes);
        FileStamp conflicting = new(
            sameLength ? accepted.AcceptedLength : accepted.AcceptedLength - 1,
            sameLength ? new string('0', 64) : accepted.Sha256);
        CountingArtifactReader reader = new(sharedBytes);
        FakeOutputWriter writer = new();
        CompositionRunService service = new(reader,
            new FakeClock([FirstTimestamp, SecondTimestamp]), writer);
        CompositionRunRequest request = CreateRequest(bindings:
        [
            new InputArtifactBinding(
                "dp-input", "dp-safe", "shared-artifact", "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary, acceptedContentStamp: accepted),
            new InputArtifactBinding(
                "tp-input", "tp-safe", "shared-artifact", "tp-input.bin",
                CompiledInputArtifactClass.Auxiliary, acceptedContentStamp: conflicting),
        ]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Equal(1, reader.ReadCount);
        CompositionIssue issue = Assert.Single(result.Report.Issues);
        Assert.Equal(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, issue.Code);
        Assert.Equal("tp-input", issue.OperationId);
        Assert.Equal("dp-input", Assert.Single(result.Report.Inputs).AddressSpaceId);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.False(result.Report.Output.Committed);
        Assert.Null(result.CommittedOutputId);
        Assert.False(writer.WasCalled);
        Assert.Empty(writer.OutputBytes);
    }

    /// <summary>Build verifies the accepted content stamp before composition consumes mutated bytes.</summary>
    [Fact]
    public async Task BuildFailsClosedWhenAcceptedArtifactChangesAtTheSameLength()
    {
        byte[] acceptedDp = [1, 2, 3, 4];
        var reader = new MutableArtifactReader(new Dictionary<string, byte[]>
        {
            ["dp-artifact"] = acceptedDp,
            ["tp-artifact"] = [9, 8, 7, 6],
        });
        var writer = new FakeOutputWriter();
        var service = new CompositionRunService(
            reader,
            new FakeClock(
            [
                FirstTimestamp,
                SecondTimestamp,
                ThirdTimestamp,
                FourthTimestamp,
            ]),
            writer);
        CompositionRunRequest request = CreateRequest(bindings:
        [
            new InputArtifactBinding(
                "dp-input",
                "dp-input",
                "dp-artifact",
                "dp-input.bin",
                CompiledInputArtifactClass.Auxiliary,
                acceptedContentStamp: FileStamp.FromBytes(acceptedDp)),
            new InputArtifactBinding(
                "tp-input",
                "tp-input",
                "tp-artifact",
                "tp-input.bin",
                CompiledInputArtifactClass.Auxiliary,
                acceptedContentStamp: FileStamp.FromBytes([9, 8, 7, 6])),
        ]);
        CompositionRunResult preview =
            Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, CancellationToken.None));
        reader.Set("dp-artifact", [1, 2, 9, 4]);

        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: true,
            CancellationToken.None));

        Assert.Equal(CompositionExecutionStatus.Failed, build.Status);
        Assert.False(writer.WasCalled);
        CompositionIssue issue = Assert.Single(build.Report.Issues);
        Assert.Equal(
            CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
            issue.Code);
        Assert.DoesNotContain(
            build.Report.Inputs,
            static input => input.AddressSpaceId == "dp-input");
        Assert.True(build.OutputBytes.IsEmpty);
    }

    private sealed class MutableArtifactReader(
        IReadOnlyDictionary<string, byte[]> artifacts)
        : IArtifactReader
    {
        private readonly Dictionary<string, byte[]> _artifacts =
            artifacts.ToDictionary(
                static pair => pair.Key,
                static pair => pair.Value,
                StringComparer.Ordinal);

        internal void Set(string artifactId, byte[] bytes)
        {
            _artifacts[artifactId] = bytes;
        }

        public ValueTask<ReadOnlyMemory<byte>> ReadAsync(
            string artifactId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(
                _artifacts[artifactId]);
        }
    }
}
