// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Guarantees kept by the non-atomic loose delivery of a primary output and its intermediate.</summary>
public sealed partial class AtomicOutputPairTests
{
    /// <summary>A read-only primary is refused before anything is published.</summary>
    [Fact]
    public async Task ReadOnlyPrimaryIsRefusedBeforePublicationAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string primary = workspace.Write("normal.bin", [7, 8]);
        File.SetAttributes(primary, FileAttributes.ReadOnly);
        try
        {
            List<string> compensated = [];
            AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true)
            {
                DeleteFile = compensated.Add,
            };

            _ = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CommitPairAsync(writer, "normal.bin"));

            // A refusal before publication leaves nothing to compensate.
            Assert.Empty(compensated);
            Assert.Equal([7, 8], await ReadAsync(workspace, primary));
            _ = Assert.Single(Directory.EnumerateFiles(workspace.Root));
        }
        finally
        {
            File.SetAttributes(primary, FileAttributes.Normal);
        }
    }

    /// <summary>A destination that turns out to be the published intermediate is refused and only this run's files go.</summary>
    [Fact]
    public async Task PrimaryAliasingTheIntermediateIsRefusedAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string earlier = workspace.Write("earlier.bin", [9]);
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true)
        {
            RefersToSameFile = static (_, _) => true,
        };

        CompositionRefusal refusal = (await CommitPairAsync(writer, "normal.bin")).Refusal!;

        Assert.Equal("ab-merge.intermediate.path-collision", Assert.Single(refusal.Issues).Code);
        Assert.Equal(earlier, Assert.Single(Directory.EnumerateFiles(workspace.Root)));
    }

    /// <summary>When the primary cannot be replaced the intermediate is removed and the earlier primary stays.</summary>
    [Fact]
    public async Task LockedPrimaryKeepsItsBytesAndRemovesTheIntermediateAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to replace a file that is held open.");
        using TempWorkspace workspace = TempWorkspace.Create();
        string primary = workspace.Write("normal.bin", [7, 8]);
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true);
        await using (FileStream held = new(primary, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Exception? failure = await Record.ExceptionAsync(() => CommitPairAsync(writer, "normal.bin"));

            Assert.True(failure is IOException or UnauthorizedAccessException);
        }

        Assert.Equal([7, 8], await ReadAsync(workspace, primary));
        _ = Assert.Single(Directory.EnumerateFiles(workspace.Root));
    }

    /// <summary>A failed rollback is part of the refusal, which names the leftover intermediate.</summary>
    [Fact]
    public async Task FailedRollbackNamesTheLeftoverIntermediateAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string intermediate = workspace.PathFor("dummy.bin");
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true)
        {
            RefersToSameFile = static (_, _) => throw new IOException("synthetic identity failure"),
            DeleteFile = path =>
            {
                if (string.Equals(path, intermediate, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException("synthetic delete failure");
                }

                File.Delete(path);
            },
        };

        CompositionRefusal refusal = (await CommitPairAsync(writer, "normal.bin")).Refusal!;

        Assert.Equal(["ab-merge.intermediate.commit-failed", "ab-merge.intermediate.cleanup-failed"],
            refusal.Issues.Select(static issue => issue.Code));
        Assert.Contains(intermediate, refusal.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(intermediate, Assert.Single(Directory.EnumerateFiles(workspace.Root)), ignoreCase: true);
    }

    /// <summary>A failed rollback after an alias refusal keeps the published diagnostic and its issue order.</summary>
    [Fact]
    public async Task FailedRollbackAfterAnAliasKeepsTheFullMessageAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string? leftover = null;
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true)
        {
            RefersToSameFile = static (_, _) => true,
            DeleteFile = path =>
            {
                if (string.Equals(Path.GetFileName(path), "dummy.bin", StringComparison.Ordinal))
                {
                    leftover = path;
                    throw new IOException("synthetic delete failure");
                }

                File.Delete(path);
            },
        };

        CompositionRefusal refusal = (await CommitPairAsync(writer, "normal.bin")).Refusal!;

        Assert.Equal(
            [
                "ab-merge.intermediate.commit-failed: The loose delivery failed (CompositionPreRunRefusalException): " +
                    $"ab-merge.intermediate.path-collision: The primary destination aliases the published intermediate '{leftover}'.",
                $"ab-merge.intermediate.cleanup-failed: Output cleanup failed; leftover path '{leftover}' (IOException).",
            ],
            refusal.Issues.Select(static issue => $"{issue.Code}: {issue.Message}"));
        Assert.Equal(leftover, Assert.Single(Directory.EnumerateFiles(workspace.Root)));
    }

    /// <summary>Cancellation requested after publication started does not leave half a delivery.</summary>
    [Fact]
    public async Task CancellationBetweenTheTwoMovesStillPublishesBothAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using CancellationTokenSource cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AtomicFileCompositionOutputWriter writer = new(workspace.Root, overwrite: true)
        {
            RefersToSameFile = (_, _) =>
            {
                cancellation.Cancel();
                return false;
            },
        };

        _ = await writer.CommitBundleAsync("normal.bin", new ReadOnlyMemory<byte>([1]),
            [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "dummy.bin",
                new ReadOnlyMemory<byte>([2]))],
            cancellation.Token);

        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal([1], await ReadAsync(workspace, workspace.PathFor("normal.bin")));
        Assert.Equal([2], await ReadAsync(workspace, workspace.PathFor("dummy.bin")));
    }

    private static Task<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitPairAsync(AtomicFileCompositionOutputWriter writer, string primaryName)
    {
        return writer.CommitBundleAsync(primaryName, new ReadOnlyMemory<byte>([1]),
            [new CompositionOutputBundleCommitArtifact("intermediate", "ab-dummy-dp", "dummy.bin",
                new ReadOnlyMemory<byte>([2]))],
            TestContext.Current.CancellationToken).AsTask();
    }

    private static async Task<byte[]> ReadAsync(TempWorkspace workspace, string path)
    {
        return (await new FileArtifactReader([workspace.Root]).ReadAsync(path, TestContext.Current.CancellationToken))
            .ToArray();
    }
}
