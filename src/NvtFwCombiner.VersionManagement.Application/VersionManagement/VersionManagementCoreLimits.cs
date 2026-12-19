using Nvt.Core.Launcher.Integration;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>The one set of admission ceilings this product passes to Core's version-management types.</summary>
internal static class VersionManagementCoreLimits
{
    internal const string ProductionRegistryId = "nvt-fw-combiner-production";

    internal const int MaximumRegistryEntries = 16;

    internal const int MaximumRelativePathCharacters = 512;

    internal static VersionManagementLimits Value { get; } = new(
        UpdateCatalogValidator.MaximumVersionCount,
        UpdateCatalogValidator.MaximumPackageBytes,
        UpdateCatalogValidator.MaximumReleaseNotesBytes,
        MaximumRelativePathCharacters,
        MaximumRegistryEntries,
        128);
}
