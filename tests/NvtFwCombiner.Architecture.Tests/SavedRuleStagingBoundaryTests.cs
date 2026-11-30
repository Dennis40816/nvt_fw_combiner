using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents staged Saved Rule declarations from becoming a production route prematurely.</summary>
public sealed class SavedRuleStagingBoundaryTests
{
    // Delete this guard only when the Saved Rule switch lands and its production
    // admission, lifecycle and single-planner integration tests replace it.
    private static readonly Regex StagedSymbols = new(
        @"\b(?:NvtFwCombiner\.Profiles\.SavedRules|SavedRuleReader|SavedRuleWriter|SavedRuleBinder|SavedRuleMigrationRegistry|SavedRuleIdHistory|BoundSavedRule|SavedRuleScope|SavedRuleDocument|SavedRuleStep|SavedRuleValue|SavedRuleInput|SavedRuleAlias|SavedRuleDeprecation|SavedRuleIdKind|SavedRuleMigration|SavedRuleResult|SavedRuleDiagnostic|SavedRuleDiagnosticCode|SavedRuleDiagnosticClass|SavedRuleDiagnosticSeverity|SavedRuleAdmissionException)\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    /// <summary>No production source outside the staged owner may reference its namespace or types.</summary>
    [Fact]
    public void ProductionCompositionRootsDoNotReferenceStagedSavedRules()
    {
        AssertRuleAdapterExistsAndStaysUnregistered(SavedRuleAdapterPath);
        Assert.True(ReferencesStagedFormat(ReadText(SavedRuleAdapterPath)));
        string sourceRoot = Path.Combine(Root.FullName, "src");
        string stagedRoot = Path.Combine(sourceRoot, "NvtFwCombiner.Profiles", "SavedRules") + Path.DirectorySeparatorChar;
        string[] externalSources = [.. Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))
            .Where(path => !path.StartsWith(stagedRoot, StringComparison.OrdinalIgnoreCase))
            .Where(path => !IsSavedRuleAdapter(Path.GetRelativePath(Root.FullName, path)))];

        Assert.NotEmpty(externalSources);
        Assert.DoesNotContain(externalSources, path => ReferencesStagedFormat(ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>The guard catches both qualified imports and unqualified direct calls.</summary>
    [Theory]
    [InlineData("using NvtFwCombiner.Profiles.SavedRules;")]
    [InlineData("SavedRuleReader.Read(text, scope);")]
    [InlineData("SavedRuleStep.Script script;")]
    public void GuardDetectsForbiddenReferences(string source)
    {
        Assert.True(ReferencesStagedFormat(source));
    }

    /// <summary>The existing storage and old-format owners remain outside the staged boundary.</summary>
    [Fact]
    public void GuardAllowsExistingLifecycleOwner()
    {
        Assert.False(ReferencesStagedFormat("ISavedRuleDocumentStorage storage; SavedRuleDocumentLifecycleUseCase lifecycle;"));
    }

    private static bool ReferencesStagedFormat(string source)
    {
        return StagedSymbols.IsMatch(source);
    }
}
