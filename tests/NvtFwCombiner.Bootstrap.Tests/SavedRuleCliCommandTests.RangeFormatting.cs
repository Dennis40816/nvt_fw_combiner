using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Characterizes the source and target range text printed by Saved Rule inspection.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Mapping output preserves both single-byte ranges and the target address space.</summary>
    [Fact]
    public async Task SavedRuleMappingsV2PrintsExactSourceAndTargetRanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject()));

        CliRunResult result = await RunCliAsync(["saved-rule", "mappings", rule]);

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Error);
        Assert.Contains(
            $"  reviewed-copy-operation: source-bin 0x0-0x0 (len 0x1) -> output-image 0x1-0x1 (len 0x1){Environment.NewLine}",
            result.Output,
            StringComparison.Ordinal);
    }
}
