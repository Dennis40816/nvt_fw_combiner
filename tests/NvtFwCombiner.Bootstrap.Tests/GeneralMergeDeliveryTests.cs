// Copyright (c) 2026. All rights reserved.
using System.Buffers;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge delivery counterexamples through Application and CLI hosts.</summary>
public sealed class GeneralMergeDeliveryTests
{
    /// <summary>Cancellation before execution and after staging opens delivers nothing new.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public async Task CancellationPreservesDestinationAndLeavesNoDelivery(
        bool atCommit, bool existingOutput, bool throughCli)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string output = existingOutput
            ? workspace.Write("output.bin", [0x77, 0x88])
            : workspace.PathFor("output.bin");
        string report = workspace.PathFor("report.json");
        GeneralAuthoringSessionPreparation prepared = await PrepareAsync(source);
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        CancelAtCommitDestination destination = new(cancellation);
        CompositionExecutionExperience execution = new(
            BootstrapTestHost.Canonical.Catalog, destination,
            static () => new CompositionExternalProcessorLease(0, null), static _ => true,
            new FakeClock(Enumerable.Repeat(DateTimeOffset.UnixEpoch, 16)),
            BootstrapTestHost.Canonical.AbMergeAuthoring, new FileContentSnapshotInspector());
        await (atCommit ? Task.CompletedTask : cancellation.CancelAsync());

        OperationCanceledException failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            throughCli ? CliTestHarness.RunAsync(BootstrapTestHost.Services, ExperienceIds.GeneralMerge,
                BuildArguments(source, output, report)[1..], cancellation.Token, execution) : execution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(prepared.AcceptedSession!,
                    new Dictionary<string, string>(StringComparer.Ordinal), build: true,
                    outputPath: output, reportPath: report),
                new CompositionRunProgressFeed(), cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(atCommit, destination.CommitEntered);
        Assert.Equal(atCommit, destination.StagingObserved);
        Assert.False(File.Exists(report));
        Assert.Equal(existingOutput, File.Exists(output));
        Assert.Equal([0x10, 0x11], await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
        Assert.Equal(existingOutput ? [output, source] : [source],
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
        Assert.Equal(existingOutput ? [0x77, 0x88] : [0x10, 0x11],
            await File.ReadAllBytesAsync(existingOutput ? output : source, TestContext.Current.CancellationToken));
    }

    /// <summary>A pre-cancelled CLI Build neither replaces a destination nor writes a report.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CliCancellationBeforeBuildLeavesNoDelivery(bool existingOutput)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string output = existingOutput
            ? workspace.Write("output.bin", [0x77, 0x88])
            : workspace.PathFor("output.bin");
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        CliRunResult result = await CliTestHarness.RunAsync(
            BuildArguments(source, output, workspace.PathFor("report.json")), cancellation.Token);

        Assert.Equal(70, result.ExitCode);
        Assert.Equal("error: operation canceled" + Environment.NewLine, result.Error);
        Assert.Equal([0x10, 0x11], await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        Assert.Equal(existingOutput ? [output, source] : [source],
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
        Assert.Equal(existingOutput ? [0x77, 0x88] : [0x10, 0x11],
            await File.ReadAllBytesAsync(existingOutput ? output : source, TestContext.Current.CancellationToken));
    }

    /// <summary>Output and report aliases cannot overwrite either the primary or auxiliary mapping source.</summary>
    [Theory]
    [InlineData(false, false, "same")]
    [InlineData(false, true, "same")]
    [InlineData(true, false, "same")]
    [InlineData(true, true, "same")]
    [InlineData(false, false, "dot")]
    [InlineData(false, true, "dot")]
    [InlineData(true, false, "dot")]
    [InlineData(true, true, "dot")]
    [InlineData(false, false, "symlink")]
    [InlineData(false, true, "symlink")]
    [InlineData(true, false, "symlink")]
    [InlineData(true, true, "symlink")]
    public async Task CliRefusesProtectedMappingAliases(bool reportAlias, bool auxiliary, string aliasForm)
    {
        ArgumentNullException.ThrowIfNull(aliasForm);
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string extra = workspace.Write("auxiliary.bin", [0x20, 0x21]);
        string protectedSource = auxiliary ? extra : source;
        string alias = aliasForm switch
        {
            "dot" => Path.Combine(workspace.Root, ".", Path.GetFileName(protectedSource)),
            "symlink" => File.CreateSymbolicLink(workspace.PathFor("alias.bin"), protectedSource).FullName,
            _ => protectedSource,
        };
        string[] before = Directory.GetFileSystemEntries(workspace.Root);

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. BuildArguments(source, reportAlias ? workspace.PathFor("output.bin") : alias,
                reportAlias ? alias : workspace.PathFor("report.json")),
                "--mapping", $"0+2+2={extra}"], TestContext.Current.CancellationToken);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains(aliasForm == "symlink" ? "Reparse points are not allowed" : "must not overwrite",
            result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        Assert.Equal([0x10, 0x11], await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
        Assert.Equal([0x20, 0x21], await File.ReadAllBytesAsync(extra, TestContext.Current.CancellationToken));
        Assert.Equal(before.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }

    private static string[] BuildArguments(string source, string output, string report)
    {
        return ["general-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+0+2={source}", "--output", output, "--report", report];
    }

    private static async Task<GeneralAuthoringSessionPreparation> PrepareAsync(string source)
    {
        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            BootstrapTestHost.Canonical, "NT51950", GeneralTestDraftFactory.CreateMergeDraft("4",
                [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "map-1", source, "0", "0", "2", acceptedFileStamp: FileStamp.FromBytes([0x10, 0x11]))]),
            TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        return prepared;
    }

    // One awaited execution owns CommitEntered; the production provider still owns protection and writing.
    private sealed class CancelAtCommitDestination(CancellationTokenSource cancellation) :
        ICompositionExecutionDestinationProvider, ICompositionOutputWriter
    {
        // The awaited execution exclusively owns this prepared destination.
        private (ICompositionOutputWriter Writer, string Directory)? _destination;

        internal bool CommitEntered { get; private set; }
        internal bool StagingObserved { get; private set; }

        public CompositionExecutionDestination Prepare(CompositionExecutionDestinationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            _destination = (new ProtectedCompositionDestinationProvider().Prepare(request).OutputWriter!,
                request.OutputDirectory);
            return new CompositionExecutionDestination(this, null);
        }

        public async ValueTask<CompositionOutputCommitReceipt> CommitAsync(
            string fileName, ReadOnlyMemory<byte> outputBytes, CancellationToken cancellationToken)
        {
            CommitEntered = true;
            (ICompositionOutputWriter writer, string directory) = _destination!.Value;
            using StagingCancellationMemory memory = new(outputBytes.ToArray(), () => CancelAfterStagingOpens(directory));
            return await writer.CommitAsync(fileName, memory.Memory, cancellationToken);
        }

        private void CancelAfterStagingOpens(string directory)
        {
            _ = Assert.Single(Directory.GetFiles(directory, "*.tmp"));
            StagingObserved = true;
            cancellation.Cancel();
        }
    }

    // The real atomic writer opens staging before reading this memory; no timing or filesystem polling.
    private sealed class StagingCancellationMemory(byte[] bytes, Action onRead) : MemoryManager<byte>
    {
        public override Memory<byte> Memory => CreateMemory(bytes.Length);

        public override Span<byte> GetSpan()
        {
            onRead();
            return bytes;
        }

        public override MemoryHandle Pin(int elementIndex = 0)
        {
            onRead();
            return bytes.AsMemory(elementIndex).Pin();
        }

        public override void Unpin()
        {
        }

        protected override void Dispose(bool disposing)
        {
        }
    }
}
