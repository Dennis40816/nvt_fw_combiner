// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents removed CLI, authoring and physical-region comparison copies from returning.</summary>
public sealed class DeduplicatedConceptOwnershipTests
{
    /// <summary>Caps the number of copies that remain of each removed concept.</summary>
    [Theory]
    [InlineData("NvtFwCombiner.Cli", "*.cs", "Output: {result.OutputFileName}", 1)]
    [InlineData("NvtFwCombiner.Cli", "*.cs", "Size: {result.OutputSize.ToString(CultureInfo.InvariantCulture)} bytes", 1)]
    [InlineData("NvtFwCombiner.Cli", "*.cs", "SHA256: {result.OutputSha256}", 1)]
    [InlineData("NvtFwCombiner.Cli", "*.cs", "Committed: {result.CommittedOutputId}", 1)]
    [InlineData("NvtFwCombiner.Cli", "*.cs", "Mutations:", 1)]
    [InlineData("NvtFwCombiner.Cli", "CliApplication.StandardMerge.cs", "CliBundleOptions.TryValidateCombination(action, options.Values, error)", 0)]
    [InlineData("NvtFwCombiner.Cli", "ReplaceCliCommandHandler.cs", "CliBundleOptions.TryValidateCombination(action, options.Values, error)", 0)]
    [InlineData("NvtFwCombiner.Application/Authoring", "AuthoringInputSlotInspection.cs", "CapabilityRouteIdentity identity,", 1)]
    [InlineData("NvtFwCombiner.Application/Metadata", "*.cs", "pair.First.RegionId == pair.Second.RegionId", 0)]
    [InlineData("NvtFwCombiner.Domain/Composition", "*.cs", "pair.First.RegionId == pair.Second.RegionId", 0)]
    public void RemovedCopyCountsCannotGrow(
        string sourceDirectory,
        string searchPattern,
        string fragment,
        int maximumCount)
    {
        string[] sources = Directory.GetFiles(
            Path.Combine(Root.FullName, "src", sourceDirectory),
            searchPattern,
            SearchOption.AllDirectories);
        Assert.NotEmpty(sources);

        ArgumentNullException.ThrowIfNull(fragment);
        int actualCount = sources.Sum(path =>
            CountOccurrences(ReadText(Path.GetRelativePath(Root.FullName, path)), fragment));

        Assert.InRange(actualCount, 0, maximumCount);
    }
}
