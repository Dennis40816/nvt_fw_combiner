// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Both loose outputs share the overwrite policy and preserve prior files on failure.</summary>
public sealed partial class AtomicOutputPairTests
{
    /// <summary>An overwrite-enabled writer replaces both existing files.</summary>
    [Fact]
    public async Task OverwriteEnabledWriterReplacesBothOutputsAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string primary = workspace.Write("normal.bin", [7, 8]);
        string intermediate = workspace.Write("dummy.bin", [9, 10]);
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true);

        _ = await CommitPairAsync(writer, "normal.bin");

        Assert.Equal([1], await ReadAsync(workspace, primary));
        Assert.Equal([2], await ReadAsync(workspace, intermediate));
        Assert.Equal(2, Directory.EnumerateFiles(workspace.Root).Count());
    }

    /// <summary>A read-only intermediate refuses publication without changing either existing file.</summary>
    [Fact]
    public async Task ReadOnlyIntermediatePreservesBothOutputsAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string primary = workspace.Write("normal.bin", [7, 8]);
        string intermediate = workspace.Write("dummy.bin", [9, 10]);
        File.SetAttributes(intermediate, FileAttributes.ReadOnly);
        try
        {
            AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true);

            CompositionPreRunRefusalException refusal = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(
                () => CommitPairAsync(writer, "normal.bin"));

            Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(refusal.Issues).Code);
            Assert.Equal([7, 8], await ReadAsync(workspace, primary));
            Assert.Equal([9, 10], await ReadAsync(workspace, intermediate));
            Assert.Equal(2, Directory.EnumerateFiles(workspace.Root).Count());
        }
        finally
        {
            File.SetAttributes(intermediate, FileAttributes.Normal);
        }
    }

    /// <summary>A failure after intermediate promotion restores its previous bytes and keeps the original exception.</summary>
    [Fact]
    public async Task FailedPrimaryPublicationRestoresExistingIntermediateAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string primary = workspace.Write("normal.bin", [7, 8]);
        string intermediate = workspace.Write("dummy.bin", [9, 10]);
        IOException failure = new("synthetic primary identity failure");
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true)
        {
            RefersToSameFile = (_, _) => throw failure,
        };

        IOException observed = await Assert.ThrowsAsync<IOException>(() => CommitPairAsync(writer, "normal.bin"));

        Assert.Same(failure, observed);
        Assert.Equal([7, 8], await ReadAsync(workspace, primary));
        Assert.Equal([9, 10], await ReadAsync(workspace, intermediate));
        Assert.Equal(2, Directory.EnumerateFiles(workspace.Root).Count());
    }
}
