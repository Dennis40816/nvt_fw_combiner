// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the temporary source selection and prevents premature IC runtime construction.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Only the one Bootstrap factory may construct a production source, currently V2.</summary>
    [Fact]
    public void ProductionHasOneV2SelectionAndNoIcConstruction()
    {
        string production = ReadProductionSources();
        string factory = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.FirmwareSource.cs");

        Assert.True(HasOnlyCurrentSelection(production));
        Assert.Equal(1, CountOccurrences(factory, "new V2BuiltInFirmwareSource("));
        Assert.DoesNotContain("catch", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("Environment.", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("AppContext.", factory, StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInV2RegistrationRegistry", ReadBootstrapSources(), StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInCanonicalCapabilityPolicy.Load", ReadText(
            "src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs"), StringComparison.Ordinal);
    }

    /// <summary>A second selection or an early IC construction violates the same architecture predicate.</summary>
    [Theory]
    [InlineData("new V2BuiltInFirmwareSource(); new V2BuiltInFirmwareSource();")]
    [InlineData("new V2BuiltInFirmwareSource(); new IcBuiltInFirmwareSource(source);")]
    [InlineData("new IcBuiltInFirmwareSource(source);")]
    public void DuplicateOrEarlySelectionsAreRejected(string production)
    {
        ArgumentNullException.ThrowIfNull(production);
        Assert.False(HasOnlyCurrentSelection(production));
    }

    private static bool HasOnlyCurrentSelection(string production)
    {
        return CountOccurrences(production, "new V2BuiltInFirmwareSource(") == 1 &&
            !production.Contains("new IcBuiltInFirmwareSource(", StringComparison.Ordinal);
    }
}
