// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Compares source-envelope inspection refusals across the IC source switch.</summary>
public sealed partial class FirmwareInspectionSnapshotTests
{
    /// <summary>IC inspection retains every V2 view refusal for a captured short DP source.</summary>
    [Theory]
    [InlineData("NT51950", 1)]
    [InlineData("NT51950", 0x20000)]
    [InlineData("NT51950", 0x35000)]
    [InlineData("NT51951", 1)]
    [InlineData("NT51951", 0x20000)]
    [InlineData("NT51951", 0x35000)]
    public void ShortDpSourceEnvelopeInspectionRetainsCompleteV2Issues(string icId, int length)
    {
        ArgumentNullException.ThrowIfNull(icId);
        CanonicalCapabilityCatalog v2Catalog = new(CanonicalCapabilityCatalogMigrationTests.CreateV2CatalogSource());
        Assert.True(v2Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        CanonicalCapabilityCompilerAdapter v2Compiler = new(v2Catalog,
            new V2BuiltInFirmwareSource().CreateDynamicCompiler().Require());
        CanonicalCapabilityCompilerAdapter icCompiler = BootstrapTestHost.Services.Compiler;
        byte[] dp = new byte[length];
        string[] slots = [CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput];

        Assert.False(v2Compiler.TryCompileStandardMerge(icId, dp, slots,
            out CompiledComposition? expected, out _, out IReadOnlyList<CompositionIssue> expectedIssues));
        Assert.False(icCompiler.TryCompileStandardMerge(icId, dp, slots,
            out CompiledComposition? actual, out _, out IReadOnlyList<CompositionIssue> actualIssues));

        Assert.Null(expected);
        Assert.Null(actual);
        Assert.NotEmpty(expectedIssues);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "SourceEnvelope.Issues"));
    }
}
