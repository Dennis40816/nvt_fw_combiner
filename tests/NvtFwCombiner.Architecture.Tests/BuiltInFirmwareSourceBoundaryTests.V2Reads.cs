// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    private static readonly string[] RetiredV2Symbols =
    [
        "V2BuiltInFirmwareSource", "BuiltInV2BundleRegistry", "BuiltInV2RegistrationRegistry",
        "CanonicalDynamicRouteInventory", "CanonicalCompiledRouteInventory", "CtrlRamV2RouteRegistry",
        "TrustedProfileBundleCatalog", "V2CompositionPlanCompiler", "V2CompositionPreparationService",
        "ProfileBundleLoader", "AcceptedPrebuiltProfileCatalog", "ProfileBundlePackageTrustIndex",
    ];

    /// <summary>The retired source, compiler frontend and bundle admission have no production symbols.</summary>
    [Fact]
    public void RetiredV2SourceHasNoProductionSymbols()
    {
        Assert.False(ContainsRetiredV2Symbol(ReadProductionSources()));
    }

    /// <summary>A restored declaration, reference or alias cannot regain a retired authority.</summary>
    [Theory]
    [InlineData("new V2BuiltInFirmwareSource();")]
    [InlineData("BuiltInV2BundleRegistry.All")]
    [InlineData("BuiltInV2RegistrationRegistry.GeneralMergeByIc")]
    [InlineData("CanonicalDynamicRouteInventory.CreateResolver()")]
    [InlineData("CanonicalCompiledRouteInventory.Resolve")]
    [InlineData("CtrlRamV2RouteRegistry.All")]
    [InlineData("class TrustedProfileBundleCatalog {}")]
    [InlineData("V2CompositionPlanCompiler.Compile")]
    [InlineData("V2CompositionPreparationService.Prepare")]
    [InlineData("ProfileBundleLoader.Load")]
    [InlineData("AcceptedPrebuiltProfileCatalog.TryAccept")]
    [InlineData("using Alias = ProfileBundlePackageTrustIndex;")]
    public void RetiredV2GuardRejectsRestoredAuthority(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Assert.True(ContainsRetiredV2Symbol(source));
    }

    /// <summary>Shared IC declaration, runtime tool catalogs and family disclosure remain permitted.</summary>
    [Fact]
    public void RetiredV2GuardAllowsSharedIcAuthorities()
    {
        Assert.False(ContainsRetiredV2Symbol(
            "IcBuiltInFirmwareSource.ReadAdmissionStatus(); BuiltInPostbuildProfileCatalog.GetProfiles(); " +
            "CanonicalCapabilityDisclosureInventory.CreateFamilySummary(ic, families);"));
    }

    private static bool ContainsRetiredV2Symbol(string source)
    {
        return RetiredV2Symbols.Any(symbol => source.Contains(symbol, StringComparison.Ordinal));
    }
}
