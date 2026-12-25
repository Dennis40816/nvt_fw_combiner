using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class FileSystemManagedVersionRepositoryTests : IDisposable
{
    private TempWorkspace? _launchWorkspace;

    /// <inheritdoc />
    public void Dispose()
    {
        _launchWorkspace?.Dispose();
    }

    // For a test that starts a real child. A child that outlives a failed test keeps files open, and a
    // `using` in the test method would then throw while deleting and replace the test's own failure.
    // Deleting after the method has ended makes xUnit report both, and the test still fails.
    private TempWorkspace CreateLaunchWorkspace()
    {
        return _launchWorkspace = TempWorkspace.Create();
    }

    private async ValueTask<T> RunWithProbeBehaviorAsync<T>(
        string behavior,
        string statePath,
        Func<CancellationToken, ValueTask<T>> launch)
    {
        T result = await RunWithProbeBehaviorUntilLifetimeExitAsync(behavior, statePath, launch);
        await ExecutableImageRelease.WaitAsync(
            _launchWorkspace!.Root, cancellationToken: TestContext.Current.CancellationToken);
        return result;
    }

    // A test retaining its own launch lease waits for image release separately, after disposing that lease.
    private async ValueTask<T> RunWithProbeBehaviorUntilLifetimeExitAsync<T>(
        string behavior,
        string statePath,
        Func<CancellationToken, ValueTask<T>> launch)
    {
        const string behaviorKey = "NVT_READY_PROBE_BEHAVIOR";
        const string markerKey = "NVT_READY_PROBE_PROCESS_MARKER";
        string marker = _launchWorkspace!.PathFor("application-process.txt");
        File.Delete(marker);
        string? priorBehavior = Environment.GetEnvironmentVariable(behaviorKey);
        string? priorMarker = Environment.GetEnvironmentVariable(markerKey);
        T result;
        try
        {
            Environment.SetEnvironmentVariable(behaviorKey, behavior);
            Environment.SetEnvironmentVariable(markerKey, marker);
            result = await launch(TestContext.Current.CancellationToken);
        }
        finally
        {
            Environment.SetEnvironmentVariable(behaviorKey, priorBehavior);
            Environment.SetEnvironmentVariable(markerKey, priorMarker);
        }
        await ReadyProbeProcessWaits.WaitForApplicationLifetimeExitAsync(statePath, marker, result!);
        return result;
    }

    private static void MutateManifest(JsonObject manifest, string mutation)
    {
        JsonArray files = manifest["files"]!.AsArray();
        JsonObject readme = files.Select(node => node!.AsObject())
            .Single(file => file["path"]!.GetValue<string>() == "README.txt");
        switch (mutation)
        {
            case "product":
                manifest["product"] = "Other";
                break;
            case "version":
                manifest["version"] = "0.10.5";
                break;
            case "role":
                readme["role"] = "arbitrary";
                break;
            case "hash":
                readme["sha256"] = new string('0', 64);
                break;
            case "size":
                readme["size"] = 99;
                break;
            case "unknown-field":
                manifest["unexpected"] = true;
                break;
            case "missing-fixed":
            case "extra-file":
                break;
            default:
                throw new InvalidOperationException($"Unknown manifest mutation '{mutation}'.");
        }
    }
}
