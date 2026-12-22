// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.ExternalTools;

/// <summary>Exercises namespace exchanges at the artifact custody acquisition boundary.</summary>
public sealed class StagedArtifactFileLeaseTests
{
    /// <summary>A link exchanged after the path check cannot borrow custody from its target.</summary>
    [Fact]
    public async Task RejectsLeafLinkSwappedBeforeRootOpen()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-artifact-link-swap");
        byte[] expected = [1, 2, 3];
        string artifact = workspace.Write("script.py", expected);
        string target = workspace.Write("target.py", expected);
        using StagedArtifactFileLease lease = new();
        bool swapped = false;

        bool accepted = await lease.ProtectAsync(
            artifact, expected, TestContext.Current.CancellationToken,
            () =>
            {
                File.Move(artifact, workspace.PathFor("original.py"));
                _ = File.CreateSymbolicLink(artifact, target);
                swapped = true;
            });

        Assert.True(swapped);
        Assert.False(accepted);
        File.Delete(artifact);
        File.WriteAllBytes(target, [4, 5, 6]);
        Assert.Equal(expected, File.ReadAllBytes(workspace.PathFor("original.py")));
    }

    /// <summary>Ancestor and leaf locks transfer together and release without locking mutable siblings.</summary>
    [Fact]
    public async Task AncestorCustodySurvivesTransferAndReleasesWithTheArtifact()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-artifact-ancestor");
        string parent = workspace.PathFor("staged");
        _ = Directory.CreateDirectory(parent);
        byte[] expected = [1, 2, 3];
        string artifact = workspace.Write("staged/script.py", expected);
        string displaced = workspace.PathFor("displaced");
        using StagedArtifactFileLease preparing = new();
        bool reachedOpen = false;

        Assert.True(await preparing.ProtectAsync(
            artifact, expected, TestContext.Current.CancellationToken,
            () =>
            {
                reachedOpen = true;
                _ = Assert.Throws<IOException>(() => Directory.Move(parent, displaced));
            }));
        Assert.True(reachedOpen);
        using StagedArtifactFileLease held = preparing.Transfer();
        preparing.Dispose();
        _ = Assert.Throws<IOException>(() => Directory.Move(parent, displaced));
        _ = Assert.Throws<IOException>(() => File.WriteAllBytes(artifact, [9]));
        string mutable = workspace.Write("staged/work.bin", [4]);
        File.WriteAllBytes(mutable, [5]);
        Assert.Equal([5], File.ReadAllBytes(mutable));

        held.Dispose();
        Directory.Move(parent, displaced);
        Assert.Equal(expected, File.ReadAllBytes(Path.Combine(displaced, "script.py")));
    }
}
