using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Checks bounded image-release waits against real Windows file handles.</summary>
public sealed class ExecutableImageReleaseTests
{
    /// <summary>A timeout names the held image relative to the watched directory.</summary>
    [Fact]
    public async Task TimeoutReportsOnlyTheRelativeHeldImagePath()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempWorkspace workspace = TempWorkspace.Create();
        string image = workspace.Write("nested/held.dll", [1]);
        _ = workspace.Write("released.exe", [2]);
        using FileStream held = new(image, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() =>
            ExecutableImageRelease.WaitAsync(
                workspace.Root, TimeSpan.FromMilliseconds(25), TestContext.Current.CancellationToken));

        Assert.Equal(
            $"Executable images are still held: {Path.Combine("nested", "held.dll")}",
            exception.Message);
    }

    /// <summary>A pending wait completes once the image's write-denying handle is released.</summary>
    [Fact]
    public async Task WaitCompletesAfterTheImageIsReleased()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempWorkspace workspace = TempWorkspace.Create();
        string image = workspace.Write("nested/held.exe", [1]);
        using FileStream held = new(image, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

        Task waiting = ExecutableImageRelease.WaitAsync(
            workspace.Root, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);
        held.Dispose();
        await waiting;
    }
}
