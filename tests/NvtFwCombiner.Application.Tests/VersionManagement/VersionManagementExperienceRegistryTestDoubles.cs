using UpdateSourceRegistryEntryStatus = Nvt.Core.Launcher.Integration.UpdateSourceRegistryEntryStatus;
using UpdateSourceRegistryEntry = Nvt.Core.Launcher.Integration.UpdateSourceRegistryEntry;
using UpdateCatalogPublicationAssertion = Nvt.Core.Launcher.Integration.UpdateCatalogPublicationAssertion;
using UpdateSourceRegistrySnapshot = Nvt.Core.Launcher.Integration.UpdateSourceRegistrySnapshot;
using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using UpdateSourceRegistryLoadResult = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadResult;
using IUpdateSourceRegistry = Nvt.Core.Launcher.Integration.IUpdateSourceRegistry;
using NvtFwCombiner.Application.VersionManagement;
using IManagedVersionRepository = Nvt.Core.Launcher.Activation.IManagedVersionRepository;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedPackageVerificationResult = Nvt.Core.Launcher.Contracts.ManagedPackageVerificationResult;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using ManagedVersionDeleteIssue = Nvt.Core.Launcher.Activation.ManagedVersionDeleteIssue;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using ManagedVersionInstallResult = Nvt.Core.Launcher.Contracts.ManagedVersionInstallResult;
using ManagedVersionInventoryReadResult = Nvt.Core.Launcher.Activation.ManagedVersionInventoryReadResult;
using UpdateCatalogContentIdentity = Nvt.Core.Launcher.Integration.UpdateCatalogContentIdentity;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;
using UpdateCatalogLoadResult = Nvt.Core.Launcher.Integration.UpdateCatalogLoadResult;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

internal static partial class VersionManagementExperienceTestSupport
{
    internal const string CatalogContentDigest =
        "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";

    internal static UpdateSourceRegistryLoadResult Registry(
        long revision,
        string digest,
        params (string Path, UpdateSourceRegistryEntryStatus Status)[] entries)
    {
        return RegistryWithPublication(
            "0.10.6",
            1,
            CatalogContentDigest,
            revision,
            digest,
            entries);
    }

    internal static UpdateSourceRegistryLoadResult RegistryWithPublication(
        string latestVersion,
        int catalogSchemaVersion,
        string catalogDigest,
        long revision,
        string digest,
        params (string Path, UpdateSourceRegistryEntryStatus Status)[] entries)
    {
        return new(
            UpdateSourceRegistrySnapshot.Create(VersionManagementCoreLimits.Value, NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation.Product,
                "nvt-fw-combiner-production",
                revision,
                new DateTimeOffset(2026, 8, 27, 0, 0, 0, TimeSpan.Zero),
                UpdateCatalogPublicationAssertion.Create(
                    latestVersion,
                    catalogSchemaVersion,
                    catalogDigest),
                digest,
                [.. entries.Select(entry => UpdateSourceRegistryEntry.Create(
                    Path.Combine(entry.Path, "update-catalog.v1.json"),
                    entry.Status))]),
            UpdateSourceRegistryLoadIssue.None);
    }

    internal static string SourcePath(string name)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine("registry-sources", name)));
    }

    internal sealed class SequenceRegistrySource(params UpdateSourceRegistryLoadResult[] results)
        : IUpdateSourceRegistry
    {
        private int _next;

        internal int LoadCount => _next;

        public ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            int index = Math.Min(Interlocked.Increment(ref _next) - 1, results.Length - 1);
            return ValueTask.FromResult(results[index]);
        }
    }

    internal sealed class PathCatalogSource(
        params (string Path, UpdateCatalogLoadResult Result)[] results) : IRootCatalogSourceTestDouble
    {
        private readonly Dictionary<string, UpdateCatalogLoadResult> _results =
            results.ToDictionary(entry => entry.Path, entry => entry.Result, StringComparer.Ordinal);

        internal List<string> LoadedRoots { get; } = [];

        public ValueTask<UpdateCatalogLoadResult> LoadAsync(
            string sourceRoot,
            CancellationToken cancellationToken)
        {
            LoadedRoots.Add(sourceRoot);
            return ValueTask.FromResult(_results.TryGetValue(sourceRoot, out UpdateCatalogLoadResult? result)
                ? WithDefaultContentIdentity(result)
                : new UpdateCatalogLoadResult(null, UpdateCatalogLoadIssue.SourceMissing));
        }
    }

    private static UpdateCatalogContentIdentity DefaultCatalogContentIdentity =>
        new(1, CatalogContentDigest);

    private static UpdateCatalogLoadResult WithDefaultContentIdentity(UpdateCatalogLoadResult result)
    {
        return result.IsSuccess && result.ContentIdentity is null
            ? result with { ContentIdentity = DefaultCatalogContentIdentity }
            : result;
    }

    internal sealed class CountingRepository(ManagedAppVersion? mismatchedVersion = null)
        : IManagedVersionRepository
    {
        private readonly HealthyRepository _inner = new();

        internal List<string> VerifiedRoots { get; } = [];

        internal List<ManagedAppVersion> VerifiedVersions { get; } = [];

        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot,
            UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken)
        {
            VerifiedRoots.Add(sourceRoot);
            VerifiedVersions.Add(package.Version);
            return package.Version == mismatchedVersion
                ? ValueTask.FromResult(new ManagedPackageVerificationResult(
                    Candidate: null,
                    ManagedVersionInstallIssue.PackageMismatch))
                : _inner.VerifyPackageAsync(sourceRoot, package, cancellationToken);
        }

        public ValueTask<ManagedVersionInstallResult> InstallAsync(
            string managedRoot,
            string sourceRoot,
            UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken)
        {
            return _inner.InstallAsync(managedRoot, sourceRoot, package, cancellationToken);
        }

        public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(
            string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions,
            ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion,
            ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken)
        {
            return _inner.InventoryAsync(
                managedRoot,
                admissions,
                activeVersion,
                lastKnownGoodVersion,
                failedActivationVersion,
                cancellationToken);
        }

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(
            string managedRoot,
            ManagedVersionAdmission admission,
            ManagedAppVersion? activeVersion,
            CancellationToken cancellationToken)
        {
            return _inner.DeleteAsync(managedRoot, admission, activeVersion, cancellationToken);
        }
    }

}
