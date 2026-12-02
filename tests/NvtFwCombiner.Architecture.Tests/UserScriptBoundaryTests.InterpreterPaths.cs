// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps configured interpreter path admission in the existing resolver.</summary>
public sealed partial class UserScriptBoundaryTests
{
    /// <summary>Settings ingestion must reuse the resolver rather than add inline copies of its path admission.</summary>
    [Fact]
    public void InterpreterPathAdmissionHasNoNewInlineCopies()
    {
        string root = RepositoryPaths.FindRepositoryRoot();

        Assert.True(IsWithinInterpreterPathAdmissionBudget(ReadProductionSources(root)));
    }

    /// <summary>A negative control proves that another inline check exceeds the retained owner budget.</summary>
    [Fact]
    public void InterpreterPathAdmissionBudgetDetectsACopiedGuard()
    {
        string path = "src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptCatalog.Copy.cs";
        string source = string.Concat(Enumerable.Repeat("Path.IsPathFullyQualified(path);", 4));

        Assert.False(IsWithinInterpreterPathAdmissionBudget([(path, source)]));
    }

    private static bool IsWithinInterpreterPathAdmissionBudget((string Path, string Source)[] sources)
    {
        // Two discovery classification checks and one configured-path predicate.
        // Lower this bound when an inline use is removed; it must not grow.
        return sources.Where(static source =>
                source.Path.StartsWith("src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptInterpreterResolver", StringComparison.Ordinal) ||
                source.Path.StartsWith("src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptCatalog", StringComparison.Ordinal))
            .Sum(static source => InterpreterPathAdmissionCalls().Matches(source.Source).Count) <= 3;
    }

    [GeneratedRegex(@"\bPath\s*\.\s*IsPathFullyQualified\s*\(")]
    private static partial Regex InterpreterPathAdmissionCalls();
}
