// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

internal static partial class RepositoryBoundaryTestSupport
{
    internal static bool IsAllowedRuleCompilerCaller(string relativePath)
    {
        string path = relativePath.Replace('\\', '/');
        return path.StartsWith("src/NvtFwCombiner.Profiles/IcFiles/", StringComparison.Ordinal) ||
            path == "src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Execution.cs";
    }
}
