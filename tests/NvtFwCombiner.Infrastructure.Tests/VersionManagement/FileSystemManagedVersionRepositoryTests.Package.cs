// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using Nvt.Core.Launcher.Contracts;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Builds the same closed update packages for repository and Launcher tests.</summary>
public sealed partial class FileSystemManagedVersionRepositoryTests
{
    private static readonly string[] WorkerProtocols = ["1.0"];
    private static readonly JsonSerializerOptions CatalogJsonOptions = new(JsonSerializerDefaults.Web);

    internal static UpdateCatalogVersionSnapshot CreatePackageForManagedSetup(
        string sourceRoot,
        string version,
        bool includeManagedLauncher = false,
        bool useStandaloneLauncherProbe = false)
    {
        return CreatePackage(
            sourceRoot,
            version,
            includeManagedLauncher: includeManagedLauncher,
            managedLauncherBytes: useStandaloneLauncherProbe
                ? WindowlessLauncherProbeBytes(Path.Combine(Environment.SystemDirectory, "where.exe"))
                : null);
    }

    // A real Bootstrap is a GUI process and starts this file without hiding a console,
    // so a console stand-in would open a terminal on the desktop of whoever runs the tests.
    internal static byte[] WindowlessLauncherProbeBytes(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        // PE header offset, then the optional header Subsystem field: 2 is the GUI subsystem.
        int subsystem = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3C)) + 0x5C;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(subsystem), 2);
        return bytes;
    }

    private static UpdateCatalogVersionSnapshot CreatePackage(string sourceRoot,
        string version,
        string? maliciousEntry = null,
        bool useReadyProbe = false,
        bool nullManifestCollections = false,
        Action<JsonObject>? mutateManifest = null,
        Action<ZipArchive, string>? mutateArchive = null,
        string? omittedPayload = null,
        Action<string>? mutatePackage = null,
        bool includeProductionContractPayload = true,
        bool omitChecksumDocument = false,
        Func<byte[], byte[]>? mutateChecksumDocument = null,
        bool includeManagedLauncher = false,
        int additionalPayloadFiles = 0,
        byte[]? managedLauncherBytes = null,
        bool includeCoreLicense = false)
    {
        string packages = Path.Combine(sourceRoot, "packages");
        _ = Directory.CreateDirectory(packages);
        string packagePath = Path.Combine(packages, $"NvtFwCombiner-v{version}-win-x64.zip");
        string packageRoot = $"NvtFwCombiner-v{version}-win-x64";
        Dictionary<string, byte[]> files = new(StringComparer.Ordinal)
        {
            ["NvtFwCombiner.exe"] = [0x4d, 0x5a, 0x01],
            ["external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe"] = [0x4d, 0x5a, 0x02],
            ["THIRD-PARTY-NOTICES.txt"] = Encoding.UTF8.GetBytes("notices"),
            ["LICENSE.txt"] = Encoding.UTF8.GetBytes("license"),
            ["README.txt"] = Encoding.UTF8.GetBytes("readme"),
        };
        if (includeProductionContractPayload)
        {
            files["docs/contracts/canonical-capability-policy-v1.json"] = Encoding.UTF8.GetBytes("{}");
            if (ManagedAppVersion.Parse(version) < ManagedAppVersion.Parse("1.3.0"))
            {
                files["profiles/built-in/package-trust-index.json"] = Encoding.UTF8.GetBytes("{}");
            }
        }
        if (includeCoreLicense)
        {
            files["licenses/Nvt.Core/LICENSE"] = Encoding.UTF8.GetBytes("core license");
        }
        if (includeManagedLauncher)
        {
            files[CoreExperienceTranslation.LauncherExecutablePath] = managedLauncherBytes ?? [0x4d, 0x5a, 0x03];
        }
        for (int index = 0; index < additionalPayloadFiles; index++)
        {
            files[$"reference/entry-{index:D4}.txt"] = [0x00];
        }
        if (useReadyProbe)
        {
            string probeRoot = Path.Combine(AppContext.BaseDirectory, "ready-probe");
            foreach (string source in Directory.EnumerateFiles(probeRoot))
            {
                string fileName = Path.GetFileName(source);
                string targetName = string.Equals(
                    fileName,
                    "NvtFwCombiner.ReadyProbe.exe",
                    StringComparison.OrdinalIgnoreCase)
                        ? "NvtFwCombiner.exe"
                        : fileName;
                files[targetName] = File.ReadAllBytes(source);
            }
        }
        byte[] manifest = CreateReleaseManifest(
            version,
            files,
            nullManifestCollections,
            mutateManifest,
            includeManagedLauncher);
        byte[] checksums = CreateChecksumDocument(files, manifest);
        if (mutateChecksumDocument is not null)
        {
            checksums = mutateChecksumDocument(checksums);
        }
        using (FileStream output = File.Create(packagePath))
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create))
        {
            WriteEntry(archive, $"{packageRoot}/RELEASE-MANIFEST.json", manifest);
            if (!omitChecksumDocument)
            {
                WriteEntry(archive, $"{packageRoot}/SHA256SUMS.txt", checksums);
            }
            foreach ((string path, byte[] bytes) in files)
            {
                if (!string.Equals(path, omittedPayload, StringComparison.Ordinal))
                {
                    WriteEntry(archive, $"{packageRoot}/{path}", bytes);
                }
            }
            if (maliciousEntry is not null)
            {
                WriteEntry(archive, maliciousEntry, [1]);
            }
            mutateArchive?.Invoke(archive, packageRoot);
        }

        mutatePackage?.Invoke(packagePath);
        byte[] packageBytes = File.ReadAllBytes(packagePath);
        string relativePackage = $"packages/NvtFwCombiner-v{version}-win-x64.zip";
        var document = new NvtFwCombiner.Contracts.VersionManagement.UpdateCatalogDocument(
            1,
            "NVT FW Combiner",
            "win-x64",
            [new(
                version,
                "2026-08-21T00:00:00Z",
                relativePackage,
                packageBytes.Length,
                Convert.ToHexStringLower(SHA256.HashData(packageBytes)),
                Convert.ToHexStringLower(SHA256.HashData(manifest)),
                $"Release {version}")]);
        UpdateCatalogVersionSnapshot snapshot = Assert.Single(UpdateCatalogValidator.Validate(document).Snapshot!.Versions);
        return snapshot;
    }

    internal static async Task WriteCatalogAsync(
        string sourceRoot,
        IReadOnlyList<UpdateCatalogVersionSnapshot> versions)
    {
        var document = new NvtFwCombiner.Contracts.VersionManagement.UpdateCatalogDocument(
            1,
            "NVT FW Combiner",
            "win-x64",
            [.. versions.Select(version => new NvtFwCombiner.Contracts.VersionManagement.UpdateCatalogVersionDocument(
                version.Version.ToString(),
                version.PublishedAt.UtcDateTime.ToString(
                    "yyyy-MM-dd'T'HH:mm:ss'Z'",
                    System.Globalization.CultureInfo.InvariantCulture),
                version.PackagePath.Value,
                version.PackageSize,
                version.PackageSha256,
                version.ReleaseManifestSha256,
                version.ReleaseNotes))]);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(
            document,
            CatalogJsonOptions);
        await File.WriteAllBytesAsync(
            Path.Combine(sourceRoot, FileSystemUpdateCatalogSource.CatalogFileName),
            bytes,
            TestContext.Current.CancellationToken);
    }

    private static byte[] CreateReleaseManifest(
        string version,
        Dictionary<string, byte[]> files,
        bool nullCollections = false,
        Action<JsonObject>? mutateManifest = null,
        bool includeManagedLauncher = false)
    {
        object[] entries = [.. files.Select(pair => new
        {
            path = pair.Key,
            size = pair.Value.Length,
            sha256 = Convert.ToHexStringLower(SHA256.HashData(pair.Value)),
            role = pair.Key switch
            {
                "NvtFwCombiner.exe" => "application",
                "THIRD-PARTY-NOTICES.txt" => "notices",
                "LICENSE.txt" or "licenses/Nvt.Core/LICENSE" => "license",
                "README.txt" => "readme",
                CoreExperienceTranslation.LauncherExecutablePath => "launcher",
                "docs/contracts/canonical-capability-policy-v1.json" => "capabilityPolicy",
                _ when pair.Key.StartsWith("profiles/built-in/", StringComparison.Ordinal) => "builtInProfile",
                _ when pair.Key.StartsWith("external-tools/", StringComparison.Ordinal) => "externalTool",
                _ when !pair.Key.Contains('/') => "application",
                _ => "reference",
            },
        })];
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = includeManagedLauncher ? "1.2" : "1.1",
            product = "NVT FW Combiner",
            version,
            sourceCommit = new string('a', 40),
            sourceTag = $"v{version}",
            runtimeIdentifier = "win-x64",
            licenseSpdx = "MIT",
            workerProtocolVersions = nullCollections ? null : WorkerProtocols,
            approvedProcessorIds = Array.Empty<string>(),
            processorBundleSha256 = new string('b', 64),
            embeddedProfileCatalogSha256 = new string('c', 64),
            embeddedSchemaBundleSha256 = new string('d', 64),
            files = nullCollections ? null : entries,
            sbomAsset = $"NvtFwCombiner-v{version}-win-x64.spdx.json",
            provenanceAsset = $"NvtFwCombiner-v{version}-win-x64.provenance.json",
        });
        JsonObject document = JsonNode.Parse(bytes)!.AsObject();
        if (includeManagedLauncher)
        {
            byte[] launcher = files[CoreExperienceTranslation.LauncherExecutablePath];
            document["versionManagementProtocolVersion"] =
                ManagedLauncherIdentity.SupportedProtocolVersion;
            document["launcher"] = JsonSerializer.SerializeToNode(new
            {
                launcherVersion = version,
                protocolVersion = ManagedLauncherIdentity.SupportedProtocolVersion,
                executableRelativePath = CoreExperienceTranslation.LauncherExecutablePath,
                size = launcher.LongLength,
                sha256 = Convert.ToHexStringLower(SHA256.HashData(launcher)),
            });
        }
        mutateManifest?.Invoke(document);
        return JsonSerializer.SerializeToUtf8Bytes(document);
    }

    private static void WriteEntry(ZipArchive archive, string path, byte[] bytes)
    {
        ZipArchiveEntry entry = archive.CreateEntry(path, CompressionLevel.NoCompression);
        using Stream output = entry.Open();
        output.Write(bytes);
    }

    private static byte[] CreateChecksumDocument(
        IReadOnlyDictionary<string, byte[]> files,
        byte[] manifest)
    {
        IEnumerable<(string Path, string Hash)> entries = files
            .Select(pair => (
                Path: pair.Key,
                Hash: Convert.ToHexStringLower(SHA256.HashData(pair.Value))))
            .Append((
                Path: "RELEASE-MANIFEST.json",
                Hash: Convert.ToHexStringLower(SHA256.HashData(manifest))))
            .OrderBy(entry => entry.Path, StringComparer.Ordinal);
        return Encoding.UTF8.GetBytes(string.Join(
            "\n",
            entries.Select(entry => $"{entry.Hash}  {entry.Path}")) + "\n");
    }
}
