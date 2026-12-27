using Nvt.Core.Launcher.Setup;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Contracts;
using ManagedVersionSeedPolicy = Nvt.Core.Launcher.Coordination.ManagedVersionSeedPolicy;
using ManagedProcessLifetimeKind = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind;
using IManagedDistributionPayloadCapture = Nvt.Core.Launcher.Setup.IManagedDistributionPayloadCapture;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class ManagedSetupRecoveryProbeTests
{
    private static ManagedSetupTransactionDocument CreateMarker(
        string root,
        string? state = null)
    {
        const string transaction = "0123456789abcdef0123456789abcdef";
        string normalizedRoot = Path.GetFullPath(root);
        string normalizedState = Path.GetFullPath(state ?? @"C:\state\version-manager-state.json");
        string rootName = Path.GetFileName(normalizedRoot);
        string markerName = Path.GetFileName(ManagedSetupPaths.GetTransactionMarkerPath(normalizedRoot));
        string stagingName = Path.GetFileName(ManagedSetupPaths.GetStagingContainerPath(normalizedRoot));
        return new(
            "1.0",
            "NVT FW Combiner",
            1,
            transaction,
            normalizedRoot,
            normalizedState,
            new(101, new string('a', 64)),
            new(202, new string('b', 64), "NvtFwCombiner.Bootstrap.exe", 303, new string('c', 64)),
            new(4, new string('d', 64), 1, "1.0.6", new string('e', 64), @"G:\AUTO\catalog.json", "registry", @"G:\AUTO", "latest", "1.0.6", "packages/app.zip", 404, new string('f', 64), new string('1', 64), "entry"),
            [rootName, markerName, $"{stagingName}/{transaction}"],
            "staging");
    }

    private static void AssertMarkerEqual(ManagedSetupTransactionDocument expected, ManagedSetupTransactionDocument actual)
    {
        Assert.Equal(expected.SchemaVersion, actual.SchemaVersion);
        Assert.Equal(expected.Product, actual.Product);
        Assert.Equal(expected.LauncherSetupProtocolVersion, actual.LauncherSetupProtocolVersion);
        Assert.Equal(expected.TransactionId, actual.TransactionId);
        Assert.Equal(expected.ManagedRootIdentity, actual.ManagedRootIdentity);
        Assert.Equal(expected.StatePathIdentity, actual.StatePathIdentity);
        Assert.Equal(expected.DistributionLauncherExecutable, actual.DistributionLauncherExecutable);
        Assert.Equal(expected.PayloadAdmission, actual.PayloadAdmission);
        Assert.Equal(expected.Candidate, actual.Candidate);
        Assert.Equal(expected.OwnedPaths, actual.OwnedPaths);
        Assert.Equal(expected.Phase, actual.Phase);
    }

    private static byte[] CanonicalPreExtractionMarkerBytes(string root, string state)
    {
        const string transaction = "0123456789abcdef0123456789abcdef";
        string rootName = Path.GetFileName(root);
        string markerName = Path.GetFileName(ManagedSetupPaths.GetTransactionMarkerPath(root));
        string stagingName = Path.GetFileName(ManagedSetupPaths.GetStagingContainerPath(root));
        static string Json(string value)
        {
            return JsonSerializer.Serialize(value);
        }
        string document = $$"""
            {
              "schemaVersion": "1.0",
              "product": "NVT FW Combiner",
              "launcherSetupProtocolVersion": 1,
              "transactionId": "{{transaction}}",
              "managedRootIdentity": {{Json(root)}},
              "statePathIdentity": {{Json(state)}},
              "distributionLauncherExecutable": {
                "size": 101,
                "sha256": "{{new string('a', 64)}}"
              },
              "payloadAdmission": {
                "descriptorSize": 202,
                "descriptorSha256": "{{new string('b', 64)}}",
                "bootstrapInstalledFileName": "NvtFwCombiner.Bootstrap.exe",
                "bootstrapSize": 303,
                "bootstrapSha256": "{{new string('c', 64)}}"
              },
              "candidate": {
                "registryRevision": 4,
                "registryDigest": "{{new string('d', 64)}}",
                "catalogSchemaVersion": 1,
                "catalogLatestVersion": "1.0.6",
                "catalogDigest": "{{new string('e', 64)}}",
                "catalogPath": "G:\\AUTO\\catalog.json",
                "registryId": "registry",
                "sourceRoot": "G:\\AUTO",
                "sourceStatus": "latest",
                "version": "1.0.6",
                "packagePath": "packages/app.zip",
                "packageSize": 404,
                "packageSha256": "{{new string('f', 64)}}",
                "releaseManifestSha256": "{{new string('1', 64)}}",
                "entryIdentity": "entry"
              },
              "ownedPaths": [
                {{Json(rootName)}},
                {{Json(markerName)}},
                {{Json($"{stagingName}/{transaction}")}}
              ],
              "phase": "staging"
            }
            """;
        return Encoding.UTF8.GetBytes(document);
    }

    private static SortedDictionary<string, string> CaptureTree(string root)
    {
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFileSystemEntries(
            root,
            "*",
            SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, path);
            snapshot[relative] = Directory.Exists(path)
                ? "directory"
                : Convert.ToBase64String(File.ReadAllBytes(path));
        }
        return snapshot;
    }

    private static async Task<byte[]> CaptureMaterializerStagingMarkerAsync()
    {
        using TempWorkspace temporary = TempWorkspace.Create("nfc-recovery");
        string root = Path.Combine(temporary.Root, "NvtFwCombiner");
        string state = Path.Combine(temporary.Root, "state", "version-manager.v1.json");
        FreshInstallationCandidate candidate = ManagedDistributionLauncherRuntimeTests.RealPackageCandidate(temporary.Root);
        File.Delete(Path.Combine(candidate.Identity.SourceRoot, candidate.Package.PackagePath.Value!.Replace('/', Path.DirectorySeparatorChar)));
        using IManagedDistributionPayloadCapture payload = await ManagedDistributionLauncherRuntimeTests.CapturePayloadAsync(temporary.Root);
        ManagedVersionAdmission admission = new(candidate.Package.Version, candidate.Package.Identity, candidate.Package.ReleaseManifestSha256);
        ManagedFirstInstallationMaterializationResult result = await new FileSystemManagedFirstInstallationRootMaterializer().MaterializeAsync(
            root, state, payload, candidate, ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(admission), TestContext.Current.CancellationToken);
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.SourceUnavailable, result.Issue);
        return File.ReadAllBytes(ManagedSetupPaths.GetTransactionMarkerPath(root));
    }

    private static async Task<byte[]> CaptureMaterializerPromotedMarkerAsync(bool recordBootstrapLaunch)
    {
        using TempWorkspace temporary = TempWorkspace.Create("nfc-recovery");
        string root = Path.Combine(temporary.Root, "NvtFwCombiner");
        string state = Path.Combine(temporary.Root, "state", "version-manager.v1.json");
        FreshInstallationCandidate candidate = ManagedDistributionLauncherRuntimeTests.RealPackageCandidate(temporary.Root);
        using IManagedDistributionPayloadCapture payload = await ManagedDistributionLauncherRuntimeTests.CapturePayloadAsync(temporary.Root);
        ManagedVersionAdmission admission = new(candidate.Package.Version, candidate.Package.Identity, candidate.Package.ReleaseManifestSha256);
        ManagedFirstInstallationMaterializationResult result = await new FileSystemManagedFirstInstallationRootMaterializer().MaterializeAsync(
            root, state, payload, candidate, ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(admission), TestContext.Current.CancellationToken);
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.None, result.Issue);
        using IManagedPromotedFirstInstallation installation = Assert.IsType<IManagedPromotedFirstInstallation>(result.Installation, exactMatch: false);
        if (recordBootstrapLaunch)
        {
            Assert.Equal(ManagedFirstInstallationTransactionIssue.None, await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        }
        installation.Dispose();
        return File.ReadAllBytes(ManagedSetupPaths.GetTransactionMarkerPath(root));
    }

    private static string LifetimeSuffix(ManagedProcessLifetimeKind kind)
    {
        return kind switch
        {
            ManagedProcessLifetimeKind.Bootstrap => Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease.BootstrapSuffix,
            ManagedProcessLifetimeKind.Application => Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease.ApplicationSuffix,
            ManagedProcessLifetimeKind.Launcher => Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease.LauncherSuffix,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "OpenJobObjectW",
        SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint OpenJobObjectForTest(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        string name);

    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "AssignProcessToJobObject",
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObjectForTest(nint job, nint process);

}
