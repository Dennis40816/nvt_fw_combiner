using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge output failure and cancellation regressions.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>An unavailable output directory is a controlled CLI error without partial output.</summary>
    [Fact]
    public async Task GeneralMergeBuildRefusesFileAsOutputDirectory()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string blocker = workspace.Write("blocked", [0x77]);
        string output = Path.Combine(blocker, "output.bin");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+1+1={source}", "--output", output,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.StartsWith("error:", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
        Assert.Equal(2, Directory.GetFiles(workspace.Root).Length);
        Assert.Empty(Directory.GetDirectories(workspace.Root));
        await using FileStream input = File.OpenRead(blocker);
        Assert.Equal(1, input.Length);
        Assert.Equal(0x77, input.ReadByte());
    }

    /// <summary>A locked destination stays intact and the CLI returns a controlled error.</summary>
    [Fact]
    public async Task GeneralMergeBuildRefusesLockedOutputWithoutPartialFile()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string output = workspace.Write("output.bin", [0x77]);
        using FileStream lockedOutput = new(output, FileMode.Open, FileAccess.Read, FileShare.None);

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+1+1={source}", "--output", output,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.StartsWith("error:", result.Error, StringComparison.Ordinal);
        Assert.Equal(1, lockedOutput.Length);
        Assert.Equal(0x77, lockedOutput.ReadByte());
        Assert.Equal(2, Directory.GetFiles(workspace.Root).Length);
        Assert.Empty(Directory.GetFiles(workspace.Root, "*.tmp"));
    }

    /// <summary>Cancellation requested inside the commit port preserves the prior complete output.</summary>
    [Fact]
    public async Task GeneralMergeCancellationAtCommitPreservesOutputAndCleansStaging()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string output = workspace.Write("output.bin", [0x77]);
        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
                BootstrapTestHost.Canonical,
                "NT51950",
                GeneralTestDraftFactory.CreateMergeDraft(
                    "4", [Mapping("map-1", source, "0", "1", "1")]),
                TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        CancelAtCommitDestination destination = new(workspace.Root, cancellation);
        CompositionExecutionExperience execution = new(
            BootstrapTestHost.Canonical.Catalog,
            destination,
            static () => new CompositionExternalProcessorLease(0, null),
            static _ => true,
            new FakeClock(Enumerable.Repeat(DateTimeOffset.UnixEpoch, 16)),
            BootstrapTestHost.Canonical.AbMergeAuthoring,
            new FileContentSnapshotInspector());
        AcceptedCompositionExecutionRequest request = new(
            prepared.AcceptedSession!,
            new Dictionary<string, string>(StringComparer.Ordinal),
            build: true,
            outputPath: output);

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => execution.ExecuteAsync(request, new CompositionRunProgressFeed(), cancellation.Token).AsTask());

        Assert.True(destination.CommitEntered);
        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Equal(2, Directory.GetFiles(workspace.Root).Length);
        Assert.Empty(Directory.GetFiles(workspace.Root, "*.tmp"));
        await using FileStream input = File.OpenRead(output);
        Assert.Equal(1, input.Length);
        Assert.Equal(0x77, input.ReadByte());
    }

    /// <summary>The CLI maps its cancellation token to the existing controlled software-error result.</summary>
    [Fact]
    public async Task GeneralMergeCliCancellationReturnsControlledError()
    {
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        CliRunResult result = await CliTestHarness.RunAsync(
            ["general-merge", "build", "--profile", "NT51950", "--size", "4"],
            cancellation.Token);

        Assert.Equal(70, result.ExitCode);
        Assert.Equal("error: operation canceled" + Environment.NewLine, result.Error);
    }

    /// <summary>Injects cancellation at the existing commit port, then exercises the real atomic writer.</summary>
    private sealed class CancelAtCommitDestination :
        ICompositionExecutionDestinationProvider,
        ICompositionOutputWriter
    {
        private readonly AtomicFileCompositionOutputWriter _writer;
        private readonly CancellationTokenSource _cancellation;

        internal CancelAtCommitDestination(string outputDirectory, CancellationTokenSource cancellation)
        {
            _writer = new AtomicFileCompositionOutputWriter(outputDirectory, overwrite: true);
            _cancellation = cancellation;
        }

        // One awaited execution owns this observation.
        internal bool CommitEntered { get; private set; }

        /// <inheritdoc />
        public CompositionExecutionDestination Prepare(CompositionExecutionDestinationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return new CompositionExecutionDestination(request.Build ? this : null, null);
        }

        /// <inheritdoc />
        public ValueTask<CompositionOutputCommitReceipt> CommitAsync(
            string fileName,
            ReadOnlyMemory<byte> outputBytes,
            CancellationToken cancellationToken)
        {
            CommitEntered = true;
            _cancellation.Cancel();
            return _writer.CommitAsync(fileName, outputBytes, cancellationToken);
        }
    }
}
