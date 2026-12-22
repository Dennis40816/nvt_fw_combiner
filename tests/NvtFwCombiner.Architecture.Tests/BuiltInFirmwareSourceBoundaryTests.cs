// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the single IC production source selection without a V2 fallback.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Bootstrap selects the same production IC source as the postbuild catalog.</summary>
    [Fact]
    public void ProductionHasOneIcSelectionAndNoV2Construction()
    {
        string production = ReadProductionSources();
        string factory = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.FirmwareSource.cs");

        Assert.True(HasOnlyCurrentSelection(production));
        Assert.Equal(1, CountOccurrences(factory, "return IcBuiltInFirmwareSource.Instance;"));
        Assert.DoesNotContain("catch", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("Environment.", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("AppContext.", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInV2RegistrationRegistry", ReadBootstrapSources(), StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInCanonicalCapabilityPolicy.Load", ReadText(
            "src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs"), StringComparison.Ordinal);
    }

    /// <summary>A second IC selection, mixed sources or a V2 selection violate the same predicate.</summary>
    [Theory]
    [InlineData("new IcBuiltInFirmwareSource(source); new IcBuiltInFirmwareSource(source);")]
    [InlineData("new(BuiltInIcTreeSource.Instance); new IcBuiltInFirmwareSource(source);")]
    [InlineData("new V2BuiltInFirmwareSource(); new V2BuiltInFirmwareSource();")]
    [InlineData("new V2BuiltInFirmwareSource(); new IcBuiltInFirmwareSource(source);")]
    [InlineData("new V2BuiltInFirmwareSource();")]
    public void DuplicateOrV2SelectionsAreRejected(string production)
    {
        ArgumentNullException.ThrowIfNull(production);
        Assert.False(HasOnlyCurrentSelection(production));
    }

    private static bool HasOnlyCurrentSelection(string production)
    {
        return CountOccurrences(production, "new IcBuiltInFirmwareSource(") +
            CountOccurrences(production, "new(BuiltInIcTreeSource.Instance)") == 1 &&
            !production.Contains("new V2BuiltInFirmwareSource(", StringComparison.Ordinal);
    }
}
