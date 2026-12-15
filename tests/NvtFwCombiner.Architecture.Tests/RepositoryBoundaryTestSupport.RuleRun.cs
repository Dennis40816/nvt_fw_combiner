// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

internal static partial class RepositoryBoundaryTestSupport
{
    internal static bool IsAllowedRuleCompilerCaller(string relativePath)
    {
        string path = relativePath.Replace('\\', '/');
        return path.StartsWith("src/NvtFwCombiner.Profiles/IcFiles/", StringComparison.Ordinal);
    }

    internal static bool IsSavedRuleAdapter(string relativePath)
    {
        return relativePath.Replace('\\', '/') is
            "src/NvtFwCombiner.Infrastructure/RuleRun/SavedRuleScriptProjection.cs";
    }
}
