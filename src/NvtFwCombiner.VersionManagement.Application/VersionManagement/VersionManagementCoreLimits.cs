using Nvt.Core.Launcher.Integration;
using NvtFwCombiner.Contracts.VersionManagement;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>The one set of admission ceilings this product passes to Core's version-management types.</summary>
internal static class VersionManagementCoreLimits
{
    internal const string ProductionRegistryId = "nvt-fw-combiner-production";

    internal const int MaximumRegistryEntries = 16;

    internal static VersionManagementLimits Value { get; } = new(
        UpdateCatalogValidator.MaximumVersionCount,
        UpdateCatalogValidator.MaximumPackageBytes,
        UpdateCatalogValidator.MaximumReleaseNotesBytes,
        ManagedRelativePathRules.MaximumCharacters,
        MaximumRegistryEntries,
        128);
}
