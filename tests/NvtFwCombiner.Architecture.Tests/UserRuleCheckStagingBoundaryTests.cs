using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps Standard, AB and Replace composition outside staged user-rule warning policy.</summary>
public sealed class UserRuleCheckStagingBoundaryTests
{
    // Remove this guard when the Saved Rule switch lands and the caller is
    // exclusively the user-rule path, protected by route integration tests.
    private static readonly Regex StagedSymbols = new(
        @"\b(?:NvtFwCombiner\.Application\.Composition\.UserRules|UserRuleCheck\w*|UserRuleResolvedLayout|UserRuleRegion(?:Reference)?|UserRuleIntegrity(?:Kind)?|UserRuleRead|UserRuleScript(?:Status|Outcome)|UserRuleStepFacts|UserRuleDpVersionStatus|CompositionIssueUserRuleDetail)\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    /// <summary>All production paths, including built-in Standard, AB and Replace, remain isolated.</summary>
    [Fact]
    public void BuiltInCompositionPathsNeverReferenceTheUserRuleClassifier()
    {
        string sourceRoot = Path.Combine(Root.FullName, "src");
        string stagedRoot = Path.Combine(sourceRoot, "NvtFwCombiner.Application", "Composition", "UserRules") + Path.DirectorySeparatorChar;
        string[] externalSources = [.. Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))
            .Where(path => !path.StartsWith(stagedRoot, StringComparison.OrdinalIgnoreCase))];

        Assert.NotEmpty(externalSources);
        Assert.DoesNotContain(externalSources, path => ReferencesStagedPolicy(ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>The guard detects namespace imports and unqualified calls or fact references.</summary>
    [Theory]
    [InlineData("using NvtFwCombiner.Application.Composition.UserRules;")]
    [InlineData("UserRuleCheckClassifier.Classify(request);")]
    [InlineData("UserRuleStepFacts step;")]
    [InlineData("CompositionIssueUserRuleDetail detail;")]
    public void GuardDetectsUserPolicyReferences(string source)
    {
        Assert.True(ReferencesStagedPolicy(source));
    }

    /// <summary>Existing composition, message and Saved Rule lifecycle owners remain permitted.</summary>
    [Fact]
    public void GuardAllowsExistingBuiltInOwners()
    {
        Assert.False(ReferencesStagedPolicy("CompositionIssueReference issue; CompositionRunService service; SavedRuleDocumentLifecycleUseCase lifecycle;"));
    }

    private static bool ReferencesStagedPolicy(string source)
    {
        return StagedSymbols.IsMatch(source);
    }
}
