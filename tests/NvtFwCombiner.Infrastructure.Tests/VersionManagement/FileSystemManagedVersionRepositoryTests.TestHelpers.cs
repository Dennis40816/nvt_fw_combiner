using System.Text.Json.Nodes;
using Nvt.Core.Launcher.Coordination;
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

    private static async ValueTask<ManagedLauncherResult> RunWithProbeBehaviorAsync(
        string behavior,
        ManagedActivationCoordinator coordinator)
    {
        const string key = "NVT_READY_PROBE_BEHAVIOR";
        string? prior = Environment.GetEnvironmentVariable(key);
        try
        {
            Environment.SetEnvironmentVariable(key, behavior);
            return await coordinator.RunAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, prior);
        }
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
