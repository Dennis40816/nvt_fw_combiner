namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class RetirementBoundaryTests
{
    /// <summary>Bootstrap remains an explicit composition root with no workflow-semantic source files.</summary>
    [Fact]
    public void LegacyRetirementLeavesBootstrapWithOnlyWiringAndLifetimeFiles()
    {
        string bootstrapRoot = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap");
        string[] actual =
        [
            .. Directory.EnumerateFiles(bootstrapRoot, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(static path => Path.GetFileName(path))
                .Order(StringComparer.Ordinal),
        ];
        string[] expected =
        [
            "ApplicationCompositionGlobalUsings.cs",
            "CompositionHostServices.CatalogProbe.cs",
            "CompositionHostServices.FirmwareSource.cs",
            "CompositionHostServices.Toolchain.cs",
            "CompositionHostServices.cs",
            "ManagedDistributionLauncherHostServices.cs",
            "UpdateSourceRegistryLocator.cs",
        ];

        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            actual);
    }

    /// <summary>Focused capability disclosure does not retain test-only workflow aliases.</summary>
    [Fact]
    public void LegacyRetirementDeletesTestOnlyCapabilityAliases()
    {
        AssertNoProductionText("HasBuiltInV2DpReplace");
    }
}
