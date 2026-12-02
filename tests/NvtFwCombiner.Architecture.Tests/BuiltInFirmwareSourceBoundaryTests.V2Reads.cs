// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Ratchets the remaining V2 registry readers during the production source migration.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    // Delete entries as consumers move. New readers require a separate owner decision.
    private static readonly HashSet<string> RemainingV2RegistryReaders = new(StringComparer.Ordinal)
    {
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCanonicalMetadataDefinitionResolver.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Ab.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Context.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.V2.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInV2Bundle.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInV2BundlePreload.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInV2RegistrationRegistry.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalCapabilityDisclosureInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalDynamicRouteInventory.Banks.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalDynamicRouteInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalFullImageMetadataInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CtrlRamV2RouteRegistry.cs",
    };

    private static readonly HashSet<string> RemainingV2InventoryReaders = new(StringComparer.Ordinal)
    {
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Ab.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Context.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.V2.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInFirmwareInspection.Metadata.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInGeneralAuthoringPlanner.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInSavedRuleAuthoring.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInV2DynamicCompilationAdapter.cs",
        "NvtFwCombiner.Infrastructure/Composition/BuiltInV2RegistrationRegistry.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalCapabilityDisclosureInventory.Families.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalCapabilityDisclosureInventory.ProfileSummaries.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalCapabilityDisclosureInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalCapabilityResolution.StandardMerge.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalCompiledRouteInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalDynamicRouteInventory.Banks.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalDynamicRouteInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CanonicalFullImageMetadataInventory.cs",
        "NvtFwCombiner.Infrastructure/Composition/CtrlRamV2RouteRegistry.cs",
        "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Disclosure.cs",
        "NvtFwCombiner.Infrastructure/Composition/SavedRuleV2Inspector.cs",
        "NvtFwCombiner.Infrastructure/Composition/V2BuiltInFirmwareSource.Metadata.cs",
        "NvtFwCombiner.Infrastructure/Composition/V2BuiltInFirmwareSource.Tools.cs",
        "NvtFwCombiner.Infrastructure/Composition/V2BuiltInFirmwareSource.cs",
    };

    private static readonly string[] V2InventorySymbols =
    [
        "BuiltInV2RegistrationRegistry",
        "BuiltInV2StandardMergeDiscovery",
        "CtrlRamV2RouteRegistry",
        "CanonicalCompiledRouteInventory",
        "CanonicalDynamicRouteInventory",
        "CanonicalFullImageMetadataInventory",
        "CanonicalCapabilityDisclosureInventory",
    ];

    /// <summary>The source switch may remove registry readers but cannot add a file to the remaining set.</summary>
    [Fact]
    public void V2RegistryReaderFilesCanOnlyShrink()
    {
        string root = Path.Combine(Root.FullName, "src");
        string[] unexpected = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal) && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal))
            .Where(path => IsUnregisteredV2Reader(Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllText(path)))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))];

        Assert.Empty(unexpected);
    }

    /// <summary>A moved inspection reader or a new consumer cannot regain access to the V2 registry.</summary>
    [Theory]
    [InlineData("NvtFwCombiner.Infrastructure/Composition/BuiltInFirmwareInspection.Metadata.cs", "BuiltInV2BundleRegistry.All", true)]
    [InlineData("NvtFwCombiner.Bootstrap/Consumer.cs", "BuiltInV2BundleRegistry.TrustIndex", true)]
    [InlineData("NvtFwCombiner.Bootstrap/Consumer.cs", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", true)]
    [InlineData("NvtFwCombiner.Bootstrap/Consumer.cs", "CanonicalDynamicRouteInventory.CreateResolver()", true)]
    [InlineData("NvtFwCombiner.Bootstrap/Consumer.cs", "firmwareSource.ReadAdmissionStatus()", false)]
    [InlineData("NvtFwCombiner.Infrastructure/Composition/BuiltInV2Bundle.cs", "BuiltInV2BundleRegistry.All", false)]
    public void V2ReaderRatchetDetectsForbiddenConsumers(string path, string source, bool refused)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(source);
        Assert.Equal(refused, IsUnregisteredV2Reader(path, source));
    }

    private static bool IsUnregisteredV2Reader(string path, string source)
    {
        return (source.Contains("BuiltInV2BundleRegistry", StringComparison.Ordinal) &&
            !RemainingV2RegistryReaders.Contains(path)) ||
            (V2InventorySymbols.Any(symbol => source.Contains(symbol, StringComparison.Ordinal)) &&
            !RemainingV2InventoryReaders.Contains(path));
    }
}
