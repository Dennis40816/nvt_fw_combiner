// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the dormant sequence seam and the built-in/library trust boundary.</summary>
public sealed partial class UserScriptBoundaryTests
{
    private const string SequenceOwner = "src/NvtFwCombiner.Application/UserScripts/UserScriptSequence.cs";

    /// <summary>Only the declared sequence owners can select the dormant execution seam.</summary>
    [Fact]
    public void SequenceHasNoProductionSelectors()
    {
        string root = RepositoryPaths.FindRepositoryRoot();
        (string Path, string Source)[] sources = ReadProductionSources(root);

        string[] allowedOwners = [SequenceOwner, "src/NvtFwCombiner.Application/RuleRun/RuleRunApplicationStages.cs",
            "src/NvtFwCombiner.Application/Composition/CompositionRunService.cs"];
        Assert.Equal(allowedOwners.Order(StringComparer.Ordinal),
            sources.Where(source => SequenceSymbol().IsMatch(source.Source))
            .Select(source => source.Path).Order(StringComparer.Ordinal));
        Assert.Empty(FindForbiddenSequenceReferences(sources));
    }

    /// <summary>Only the declared owner and future user-rule adapter directory can reference the sequence.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Application/Authoring/StandardMergeAuthoringExperience.cs")]
    [InlineData("src/NvtFwCombiner.Application/Authoring/AbMergeAuthoringExperience.cs")]
    [InlineData("src/NvtFwCombiner.Application/Authoring/CtrlRamAuthoringExperience.cs")]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/Loader.cs")]
    [InlineData("src/NvtFwCombiner.Bootstrap/RunFactory.cs")]
    [InlineData("src/NvtFwCombiner.Application/UserRulesExtra/Adapter.cs")]
    [InlineData("src/NvtFwCombiner.Application/RuleRun/RuleRunApplicationStages.BuiltIn.cs")]
    [InlineData("src/NvtFwCombiner.Application/RuleRun/Nested/RuleRunApplicationStages.cs")]
    [InlineData("src/NvtFwCombiner.Application/Composition/Nested/CompositionRunService.cs")]
    [InlineData("src/NvtFwCombiner.Application/Composition/CompositionRunService.Copy.cs")]
    public void SequenceGuardRejectsBuiltInAndUnrelatedCallers(string path)
    {
        Assert.Equal([path], FindForbiddenSequenceReferences([(path, "new UserScriptSequence(host, library, approvals)")]));
    }

    /// <summary>The allowed future adapter directory is exact and case-sensitive.</summary>
    [Fact]
    public void SequenceGuardAdmitsOnlyDeclaredUserRuleSeam()
    {
        Assert.Empty(FindForbiddenSequenceReferences(
            [(SequenceOwner, "class UserScriptSequence"),
                ("src/NvtFwCombiner.Application/Composition/CompositionRunService.cs", "UserScriptSequence sequence;"),
                ("src/NvtFwCombiner.Application/UserRules/ScriptAdapter.cs", "UserScriptSequence sequence;")]));
    }

    /// <summary>Built-in profile and IC code cannot depend on any user-script library or sequence contract.</summary>
    [Fact]
    public void BuiltInAndIcCodeCannotReferenceScriptLibrary()
    {
        string root = RepositoryPaths.FindRepositoryRoot();

        Assert.Empty(FindForbiddenLibraryReferences(ReadProductionSources(root)));
    }

    /// <summary>Negative controls detect interface, concrete and fully qualified references.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/Loader.cs", "IUserScriptLibrary library;")]
    [InlineData("src/NvtFwCombiner.Profiles/BuiltIn/Rules.cs", "new UserScriptLibrary(folder, clock);")]
    [InlineData("src/NvtFwCombiner.Application/Authoring/AbMergeAuthoringExperience.cs", "Application.UserScripts.IUserScriptLibrary library;")]
    [InlineData("src/NvtFwCombiner.Application/Authoring/StandardMergeAuthoringExperience.cs", "UserScriptSequence sequence;")]
    [InlineData("src/NvtFwCombiner.Application/Authoring/CtrlRamAuthoringExperience.cs", "UserScriptLibraryResult result;")]
    [InlineData("src/NvtFwCombiner.Infrastructure/Composition/BuiltInV2Bundle.cs", "IUserScriptLibrary library;")]
    [InlineData("src/NvtFwCombiner.Infrastructure/IcFiles/Loader.cs", "IUserScriptLibrary library;")]
    [InlineData("src/NvtFwCombiner.Infrastructure/Composition/TrustedProfileBundleCatalogProjection.cs", "UserScriptLibraryResult result;")]
    public void LibraryGuardDetectsForbiddenBuiltInDependency(string path, string source)
    {
        Assert.Equal([path], FindForbiddenLibraryReferences([(path, source)]));
    }

    private static (string Path, string Source)[] ReadProductionSources(string root)
    {
        return [.. Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Replace('\\', '/').Split('/').Any(segment => segment is "bin" or "obj"))
            .Select(path => (Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllText(path)))];
    }

    private static string[] FindForbiddenSequenceReferences(IEnumerable<(string Path, string Source)> sources)
    {
        // Exact dormant owners only; Bootstrap/Desktop registration remains a separate slice.
        return [.. sources.Where(source => SequenceSymbol().IsMatch(source.Source))
            .Where(source => source.Path != SequenceOwner &&
                source.Path != "src/NvtFwCombiner.Application/RuleRun/RuleRunApplicationStages.cs" &&
                source.Path != "src/NvtFwCombiner.Application/Composition/CompositionRunService.cs" &&
                !source.Path.StartsWith("src/NvtFwCombiner.Application/UserRules/", StringComparison.Ordinal))
            .Select(source => source.Path).Order(StringComparer.Ordinal)];
    }

    private static string[] FindForbiddenLibraryReferences(IEnumerable<(string Path, string Source)> sources)
    {
        return [.. sources.Where(source => IsBuiltInOrIcSource(source.Path))
            .Where(source => LibrarySymbol().IsMatch(source.Source))
            .Select(source => source.Path).Order(StringComparer.Ordinal)];
    }

    private static bool IsBuiltInOrIcSource(string path)
    {
        string name = Path.GetFileName(path);
        return path.StartsWith("src/NvtFwCombiner.Profiles/", StringComparison.Ordinal) ||
            path.Contains("/IcFiles/", StringComparison.Ordinal) ||
            name.StartsWith("BuiltIn", StringComparison.Ordinal) ||
            name.StartsWith("IBuiltIn", StringComparison.Ordinal) ||
            name.StartsWith("TrustedProfileBundleCatalog", StringComparison.Ordinal) ||
            (path.StartsWith("src/NvtFwCombiner.Application/Authoring/", StringComparison.Ordinal) &&
                (name.StartsWith("Standard", StringComparison.Ordinal) || name.StartsWith("Ab", StringComparison.Ordinal) ||
                    name.StartsWith("CtrlRam", StringComparison.Ordinal)));
    }

    [GeneratedRegex(@"\bUserScriptSequence\b")]
    private static partial Regex SequenceSymbol();

    [GeneratedRegex(@"\b(?:I?UserScriptLibrary\w*|UserScriptSequence\w*)\b")]
    private static partial Regex LibrarySymbol();
}
