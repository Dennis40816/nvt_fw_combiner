// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Failure and create-only protection for paired output publication.</summary>
public sealed partial class AtomicOutputPairTests
{
    /// <summary>A path in the intermediate name is a destination refusal before staging either file.</summary>
    [Fact]
    public async Task IntermediatePathIsRefusedBeforeStagingAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        AtomicFileCompositionOutputWriter writer = new(workspace.Root);

        CompositionPreRunRefusalException refusal = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(() =>
            writer.CommitBundleAsync("normal.bin", new ReadOnlyMemory<byte>([1]),
                [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "sub/dummy.bin",
                    new ReadOnlyMemory<byte>([2]))], TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(refusal.Issues).Code);
        string detail = new ArgumentException("File name must be a plain filename without path syntax.", "fileName").Message;
        Assert.Equal($"The mandatory intermediate could not be published (ArgumentException): {detail}",
            refusal.Issues[0].Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>A primary promotion failure rolls back the intermediate and clears every staging file.</summary>
    [Fact]
    public async Task PrimaryPromotionFailureLeavesNoNewFilesAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        _ = Directory.CreateDirectory(workspace.PathFor("normal.bin"));
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true);

        Exception? failure = await Record.ExceptionAsync(() => writer.CommitBundleAsync("normal.bin", new ReadOnlyMemory<byte>([1]),
            [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "dummy.bin", new ReadOnlyMemory<byte>([2]))],
            TestContext.Current.CancellationToken).AsTask());

        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.True(Directory.Exists(workspace.PathFor("normal.bin")));
        Assert.Empty(Directory.EnumerateFiles(workspace.Root));
    }

    /// <summary>A create-only writer cannot overwrite the intermediate.</summary>
    [Fact]
    public async Task ExistingSecondaryRemainsUnchangedAndPrimaryIsNotCreatedAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string intermediate = workspace.Write("dummy.bin", [7, 8]);
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: false);

        CompositionPreRunRefusalException refusal = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(() => writer.CommitBundleAsync("normal.bin", new ReadOnlyMemory<byte>([1]),
            [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "dummy.bin", new ReadOnlyMemory<byte>([2]))],
            TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(refusal.Issues).Code);
        Assert.False(File.Exists(workspace.PathFor("normal.bin")));
        Assert.Equal([7, 8], (await new FileArtifactReader([workspace.Root]).ReadAsync(intermediate, TestContext.Current.CancellationToken)).ToArray());
        _ = Assert.Single(Directory.EnumerateFiles(workspace.Root));
    }

    /// <summary>The writer rejects equal primary and intermediate names before staging.</summary>
    [Fact]
    public async Task EqualNamesAreRejectedWithoutOutputAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true);

        _ = await Assert.ThrowsAsync<IOException>(() => writer.CommitBundleAsync("same.bin", new ReadOnlyMemory<byte>([1]),
            [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "SAME.bin", new ReadOnlyMemory<byte>([2]))],
            TestContext.Current.CancellationToken).AsTask());

        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }
}
