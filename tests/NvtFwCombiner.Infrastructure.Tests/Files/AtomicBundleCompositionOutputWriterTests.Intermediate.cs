// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Bundle refusals identify only failures caused by the intermediate.</summary>
public sealed partial class AtomicBundleCompositionOutputWriterTests
{
    /// <summary>Primary and source staging failures retain their original exception and leave no partial delivery.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task PrimaryAndSourceWriteFailuresRetainTheirOriginalExceptionAsync(int writeNumber)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        AtomicBundleCompositionOutputWriter writer = CreateIntermediateBundleWriter(workspace, writeNumber);

        IOException failure = await Assert.ThrowsAsync<IOException>(() => CommitIntermediateBundleAsync(writer));

        Assert.Equal("Injected staging failure.", failure.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>An intermediate staging failure retains its typed code and leaves no partial delivery.</summary>
    [Fact]
    public async Task IntermediateWriteFailureRemainsTypedAndPublishesNothingAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        AtomicBundleCompositionOutputWriter writer = CreateIntermediateBundleWriter(workspace, writeNumber: 2);

        CompositionPreRunRefusalException failure = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(
            () => CommitIntermediateBundleAsync(writer));

        Assert.Equal("ab-merge.intermediate.commit-failed", Assert.Single(failure.Issues).Code);
        Assert.Contains("Injected staging failure.", failure.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    private static AtomicBundleCompositionOutputWriter CreateIntermediateBundleWriter(TempWorkspace workspace, int writeNumber)
    {
        return new AtomicBundleCompositionOutputWriter(workspace.Root, "bundle",
            [new AtomicBundleArtifact("source", "source.bin", workspace.PathFor("input.bin"), [3])],
            new ThrowingBundleFileWriter(writeNumber),
            [new AtomicBundlePlannedArtifact("intermediate", "ab-dummy-dp", "dummy.bin")]);
    }

    private static Task<CompositionOutputCommitReceipt> CommitIntermediateBundleAsync(AtomicBundleCompositionOutputWriter writer)
    {
        return writer.CommitBundleAsync("output.bin", new ReadOnlyMemory<byte>([1]),
            [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "dummy.bin", new ReadOnlyMemory<byte>([2]))],
            TestContext.Current.CancellationToken).AsTask();
    }
}
