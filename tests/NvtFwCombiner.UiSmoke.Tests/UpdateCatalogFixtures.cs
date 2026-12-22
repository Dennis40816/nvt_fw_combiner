using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;
using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Builds Core catalog snapshots under the product's admission limits for presentation tests.</summary>
internal static class UpdateCatalogFixtures
{
    internal static UpdateCatalogVersionSnapshot Version(
        ManagedAppVersion version, DateTimeOffset publishedAt, UpdateCatalogPackagePath packagePath, long packageSize,
        string packageSha256, string releaseManifestSha256, string releaseNotes)
    {
        return UpdateCatalogVersionSnapshot.Create(
            VersionManagementCoreLimits.Value.MaximumPackageBytes, VersionManagementCoreLimits.Value.MaximumReleaseNoteBytes,
            version, publishedAt, packagePath, packageSize, packageSha256, releaseManifestSha256, releaseNotes,
            UpdateNotificationPolicy.Notify);
    }

    internal static UpdateCatalogSnapshot Catalog(IReadOnlyList<UpdateCatalogVersionSnapshot> versions)
    {
        return UpdateCatalogSnapshot.Create(VersionManagementCoreLimits.Value, versions);
    }
}
