using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Contracts.VersionManagement;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Tests fail-closed admission of untrusted update-catalog metadata.</summary>
public sealed class UpdateCatalogValidatorTests
{
    private const string PackageHash =
        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string ManifestHash =
        "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789";

    /// <summary>Valid entries are normalized and ordered without changing their identity.</summary>
    [Fact]
    public void ValidCatalogPublishesCanonicalDescendingVersionsAndNewestUpdate()
    {
        UpdateCatalogDocument document = Catalog(
            Version("0.10.5", "2026-08-19T00:00:00Z"),
            Version("1.0.0", "2026-08-21T00:00:00Z"),
            Version("0.10.6", "2026-08-20T00:00:00Z"));

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(document);

        Assert.True(result.IsValid);
        UpdateCatalogSnapshot snapshot = Assert.IsType<UpdateCatalogSnapshot>(result.Snapshot);
        Assert.Equal(["1.0.0", "0.10.6", "0.10.5"], snapshot.Versions.Select(item => item.Version.ToString()));
        Assert.Equal(
            "1.0.0",
            snapshot.FindNewestNewerThan(ManagedAppVersion.Parse("0.10.5"))?.Version.ToString());
        Assert.Null(snapshot.FindNewestNewerThan(ManagedAppVersion.Parse("1.0.0")));
        Assert.All(snapshot.Versions, entry =>
            Assert.Equal(UpdateNotificationPolicy.Notify, entry.NotificationPolicy));
    }

    /// <summary>Catalog v2 admits only its required closed notification policy and preserves package identity.</summary>
    [Fact]
    public void ValidCatalogV2PublishesRequiredPolicyWithoutChangingPackageIdentity()
    {
        var document = new UpdateCatalogV2Document(
            2,
            "NVT FW Combiner",
            "win-x64",
            [
                VersionV2("1.0.8", "manual-only"),
                VersionV2("1.0.7", "notify"),
            ]);

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(document);

        UpdateCatalogSnapshot snapshot = Assert.IsType<UpdateCatalogSnapshot>(result.Snapshot);
        Assert.Equal(
            [UpdateNotificationPolicy.ManualOnly, UpdateNotificationPolicy.Notify],
            snapshot.Versions.Select(entry => entry.NotificationPolicy));
        Assert.DoesNotContain("manual-only", snapshot.Versions[0].Identity, StringComparison.Ordinal);
        Assert.Equal(
            "1.0.7",
            snapshot.FindNewestNotifyNewerThan(ManagedAppVersion.Parse("1.0.6"))?.Version.ToString());
    }

    /// <summary>Missing, case-variant, and unknown Catalog v2 policies fail the complete document.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("Manual-Only")]
    [InlineData("NOTIFY")]
    [InlineData("silent")]
    public void InvalidCatalogV2PolicyFailsClosed(string? policy)
    {
        var document = new UpdateCatalogV2Document(
            2,
            "NVT FW Combiner",
            "win-x64",
            [VersionV2("1.0.8", policy)]);

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue =>
            issue.Code == UpdateCatalogIssueCode.InvalidNotificationPolicy);
    }

    /// <summary>Moving the configured source folder does not change a package identity.</summary>
    [Fact]
    public void PackageIdentityDoesNotIncludeConfiguredSourcePath()
    {
        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(
            Catalog(Version("0.10.6", "2026-08-21T00:00:00Z")));

        UpdateCatalogVersionSnapshot version = Assert.Single(Assert.IsType<UpdateCatalogSnapshot>(result.Snapshot).Versions);

        Assert.Equal("packages/NvtFwCombiner-v0.10.6-win-x64.zip", version.PackagePath.Value);
        Assert.DoesNotContain("C:", version.Identity, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\\", version.Identity, StringComparison.Ordinal);
        Assert.Contains(PackageHash, version.Identity, StringComparison.Ordinal);
    }

    /// <summary>Every stable version uses one temporary bounded complete-package allowance.</summary>
    [Theory]
    [InlineData("0.10.6", 134_217_728, true)]
    [InlineData("0.10.6", 134_217_729, false)]
    [InlineData("1.0.2", 134_217_728, true)]
    [InlineData("1.0.2", 134_217_729, false)]
    [InlineData("2.0.0", 134_217_728, true)]
    [InlineData("2.0.0", 134_217_729, false)]
    [InlineData("1.0.2", 0, false)]
    [InlineData("1.0.2", -1, false)]
    public void PackageSizeCeilingIsVersionIndependent(
        string version,
        long packageSize,
        bool expectedValid)
    {
        UpdateCatalogVersionDocument entry = Version(version, "2026-08-21T00:00:00Z") with
        {
            PackageSize = packageSize,
        };

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(Catalog(entry));

        Assert.Equal(expectedValid, result.IsValid);
        Assert.Equal(
            !expectedValid,
            result.Issues.Any(issue => issue.Code == UpdateCatalogIssueCode.InvalidPackageSize));
    }

    /// <summary>Every invalid catalog shape fails closed with a stable issue.</summary>
    [Fact]
    public void InvalidCatalogFailsClosedWithStableIssue()
    {
        foreach ((UpdateCatalogDocument document, UpdateCatalogIssueCode expectedIssue) in InvalidCatalogs())
        {
            UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(document);

            Assert.False(result.IsValid);
            Assert.Null(result.Snapshot);
            Assert.Contains(result.Issues, issue => issue.Code == expectedIssue);
        }
    }

    /// <summary>Every forbidden relative-path shape is rejected before filesystem access.</summary>
    [Theory]
    [MemberData(nameof(UnsafePackagePaths))]
    public void UnsafePackagePathShapesFailClosed(string packagePath)
    {
        UpdateCatalogVersionDocument version = Version("0.10.6", "2026-08-21T00:00:00Z") with
        {
            PackagePath = packagePath,
        };

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(Catalog(version));

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == UpdateCatalogIssueCode.UnsafePackagePath);
    }

    /// <summary>A null package path is rejected without dereference or filesystem access.</summary>
    [Fact]
    public void NullPackagePathFailsClosed()
    {
        UpdateCatalogVersionDocument version = Version("0.10.6", "2026-08-21T00:00:00Z") with
        {
            PackagePath = null,
        };

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(Catalog(version));

        Assert.Contains(result.Issues, issue => issue.Code == UpdateCatalogIssueCode.UnsafePackagePath);
    }

    /// <summary>A missing versions collection is an empty catalog, never a null-reference escape.</summary>
    [Fact]
    public void NullVersionsCollectionFailsClosedAsEmpty()
    {
        var document = new UpdateCatalogDocument(1, "NVT FW Combiner", "win-x64", null);

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(document);

        Assert.False(result.IsValid);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == UpdateCatalogIssueCode.EmptyVersions);
    }

    /// <summary>The normative schema requires release notes even when the text is empty.</summary>
    [Fact]
    public void NullReleaseNotesFailClosedInsteadOfBecomingAnOptionalField()
    {
        UpdateCatalogVersionDocument version = Version("0.10.6", "2026-08-21T00:00:00Z") with
        {
            ReleaseNotes = null,
        };

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(Catalog(version));

        Assert.False(result.IsValid);
        Assert.Null(result.Snapshot);
    }

    /// <summary>Runtime timestamp admission matches the schema's canonical UTC date-time grammar.</summary>
    [Theory]
    [InlineData("2026-08-21 00:00:00Z")]
    [InlineData("2026-08-21T00:00Z")]
    public void NonCanonicalUtcTimestampFailsClosed(string publishedAt)
    {
        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(
            Catalog(Version("0.10.6", publishedAt)));

        Assert.False(result.IsValid);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == UpdateCatalogIssueCode.InvalidPublishedAt);
    }

    /// <summary>Windows device names never become a catalog-owned filesystem identity.</summary>
    [Theory]
    [InlineData("packages/CON/update.zip")]
    [InlineData("packages/nul.zip")]
    [InlineData("packages/COM1.bin/update.zip")]
    [InlineData("packages/LPT9/update.zip")]
    [InlineData("packages/CONIN$/update.zip")]
    public void WindowsDeviceNamesFailClosed(string packagePath)
    {
        UpdateCatalogVersionDocument version = Version("0.10.6", "2026-08-21T00:00:00Z") with
        {
            PackagePath = packagePath,
        };

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(Catalog(version));

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == UpdateCatalogIssueCode.UnsafePackagePath);
    }

    /// <summary>The catalog entry-count ceiling fails the complete catalog without partial publication.</summary>
    [Fact]
    public void TooManyVersionsFailClosedWithoutPartialCatalog()
    {
        UpdateCatalogVersionDocument[] versions = [.. Enumerable.Range(0, UpdateCatalogValidator.MaximumVersionCount + 1)
            .Select(index => Version($"1.0.{index}", "2026-08-21T00:00:00Z"))];

        UpdateCatalogValidationResult result = UpdateCatalogValidator.Validate(Catalog(versions));

        Assert.False(result.IsValid);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == UpdateCatalogIssueCode.TooManyVersions);
    }

    /// <summary>Core preserves the managed relative-file grammar, including its exact length boundary.</summary>
    [Theory]
    [MemberData(nameof(RelativeFilePathCases))]
    public void RelativeFilePathsPreserveManagedAdmission(string? path, bool expectedSafe)
    {
        Assert.Equal(expectedSafe, ContractValidation.IsSafeRelativePath(path));
    }

    /// <summary>Character, segment, device-name and length cases frozen before adopting Core's rule.</summary>
    public static TheoryData<string?, bool> RelativeFilePathCases
    {
        get
        {
            var cases = new TheoryData<string?, bool>
            {
                { null, false },
                { string.Empty, false },
            };
            string[] invalidPaths =
            [
                " ", "\t", "/a", @"\a", @"a\b", ":a", "a:b", ".", "..",
                "a/./b", "a/../b", "a ", "a.", "a /b", "a./b", "a//b", "a/", "a/ /b",
            ];
            foreach (string path in invalidPaths)
            {
                cases.Add(path, false);
            }
            for (char character = '\0'; character < ' '; character++)
            {
                cases.Add($"a{character}b", false);
            }
            foreach (char character in "<>\"|?*")
            {
                cases.Add($"a{character}b", false);
            }
            string[] deviceNames =
            [
                "CON", "con", "PRN", "AUX", "NUL", "COM1", "COM9", "LPT1", "LPT9",
                "CONIN$", "CONOUT$", "CLOCK$",
            ];
            foreach (string deviceName in deviceNames)
            {
                cases.Add(deviceName, false);
                cases.Add(deviceName + ".txt", false);
            }
            string[] validPaths =
            [
                "COM0", "COM0.txt", "LPT0", "LPT0.txt", "a", "a/b", "a b/c.txt", "packages/update.zip",
            ];
            foreach (string path in validPaths)
            {
                cases.Add(path, true);
            }
            cases.Add(new string('a', 512), true);
            cases.Add(new string('a', 513), false);
            return cases;
        }
    }

    /// <summary>Forbidden package path values that exercise every bounded path clause.</summary>
    public static TheoryData<string> UnsafePackagePaths =>
    [
        string.Empty,
        " ",
        ".zip",
        new string('a', 513) + ".zip",
        "/absolute.zip",
        @"packages\file.zip",
        "packages:file.zip",
        "packages/\u0001.zip",
        "packages/file.bin",
        "packages//file.zip",
        "packages/./file.zip",
        "packages/../file.zip",
        "packages/name /file.zip",
        "packages/name./file.zip",
    ];

    private static IEnumerable<(UpdateCatalogDocument Document, UpdateCatalogIssueCode Issue)> InvalidCatalogs()
    {
        UpdateCatalogVersionDocument valid = Version("0.10.6", "2026-08-21T00:00:00Z");
        yield return (new(2, "NVT FW Combiner", "win-x64", [valid]), UpdateCatalogIssueCode.InvalidSchemaVersion);
        yield return (new(1, "Other", "win-x64", [valid]), UpdateCatalogIssueCode.InvalidProduct);
        yield return (new(1, "NVT FW Combiner", "linux-x64", [valid]), UpdateCatalogIssueCode.InvalidRuntimeIdentifier);
        yield return (Catalog(valid with { Version = "0.10.6-beta.1" }), UpdateCatalogIssueCode.InvalidVersion);
        yield return (Catalog(valid with { PublishedAt = "2026-08-21T08:00:00+08:00" }), UpdateCatalogIssueCode.InvalidPublishedAt);
        yield return (Catalog(valid with { PackagePath = "../escape.zip" }), UpdateCatalogIssueCode.UnsafePackagePath);
        yield return (Catalog(valid with { PackagePath = "C:/escape.zip" }), UpdateCatalogIssueCode.UnsafePackagePath);
        yield return (Catalog(valid with { PackageSize = 0 }), UpdateCatalogIssueCode.InvalidPackageSize);
        yield return (Catalog(valid with { PackageSize = 134_217_729 }), UpdateCatalogIssueCode.InvalidPackageSize);
        yield return (Catalog(valid with { PackageSha256 = "ABC" }), UpdateCatalogIssueCode.InvalidSha256);
        yield return (Catalog(valid with { PackageSha256 = new string('A', 64) }), UpdateCatalogIssueCode.InvalidSha256);
        yield return (Catalog(valid with { PackageSha256 = new string('g', 64) }), UpdateCatalogIssueCode.InvalidSha256);
        yield return (Catalog(valid with { ReleaseManifestSha256 = "xyz" }), UpdateCatalogIssueCode.InvalidSha256);
        yield return (Catalog(valid with { ReleaseNotes = new string('x', 65_537) }), UpdateCatalogIssueCode.ReleaseNotesTooLarge);
        yield return (Catalog(valid, valid), UpdateCatalogIssueCode.DuplicateVersion);
        yield return (new(1, "NVT FW Combiner", "win-x64", []), UpdateCatalogIssueCode.EmptyVersions);
        yield return (new(1, "NVT FW Combiner", "win-x64", [null]), UpdateCatalogIssueCode.InvalidVersion);
    }

    private static UpdateCatalogDocument Catalog(params UpdateCatalogVersionDocument[] versions)
    {
        return new(1, "NVT FW Combiner", "win-x64", versions);
    }

    private static UpdateCatalogVersionDocument Version(string version, string publishedAt)
    {
        return new(
            version,
            publishedAt,
            $"packages/NvtFwCombiner-v{version}-win-x64.zip",
            42,
            PackageHash,
            ManifestHash,
            $"Release {version}");
    }

    private static UpdateCatalogV2VersionDocument VersionV2(string version, string? policy)
    {
        return new(
            version,
            "2026-09-01T00:00:00Z",
            $"packages/NvtFwCombiner-v{version}-win-x64.zip",
            42,
            PackageHash,
            ManifestHash,
            $"Release {version}",
            policy);
    }
}
