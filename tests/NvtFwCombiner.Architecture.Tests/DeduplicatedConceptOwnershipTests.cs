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
    [InlineData("NvtFwCombiner.Application/Capabilities", "RuntimeReferenceCompilationProof*.cs", "context.Geometry.Regions.Single(", 0)]
    [InlineData("NvtFwCombiner.Domain/Composition", "*.cs", "pair.First.RegionId == pair.Second.RegionId", 0)]
    [InlineData("NvtFwCombiner.Profiles/IcFiles", "IcRuleCompiler*.cs", "foreach (IcSourceCheck check in selection.Layout.SourceChecks)", 0)]
    [InlineData("NvtFwCombiner.Profiles/IcFiles", "IcRuleCompiler*.cs", "SourceEnvelopeProfileBinding? binding = declaration?.Binding;", 0)]
    [InlineData("NvtFwCombiner.Profiles/IcFiles", "IcRuleCompiler*.cs", "check.UniformIssueCode == policy.UniformSourceIssueCode", 0)]
    [InlineData("NvtFwCombiner.Profiles/IcFiles", "IcSourceContracts.cs", "foreach (IcSourceCheck check in selection.Layout.SourceChecks)", 1)]
    [InlineData("NvtFwCombiner.Profiles/IcFiles", "IcSourceContracts.cs", "SourceEnvelopeProfileBinding? binding = declaration?.Binding;", 1)]
    [InlineData("NvtFwCombiner.Profiles/IcFiles", "IcSourceContracts.cs", "check.UniformIssueCode == policy.UniformSourceIssueCode", 1)]
    [InlineData("NvtFwCombiner.Infrastructure/Composition", "*.cs", "The Customized Merge V2 candidate is currently admitted only for explicitly registered members.", 1)]
    [InlineData("NvtFwCombiner.Infrastructure/Composition", "*.cs", "The selected member has no Customized Merge publication.", 0)]
    [InlineData("NvtFwCombiner.Infrastructure/Composition", "*.cs", " / Customized Merge parent is registered.", 1)]
    [InlineData("NvtFwCombiner.Infrastructure/Composition", "*.cs", " / IC Customized Merge parent is available.", 0)]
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
