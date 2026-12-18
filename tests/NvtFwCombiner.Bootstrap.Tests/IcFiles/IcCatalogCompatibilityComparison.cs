// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static class IcCatalogCompatibilityComparison
{
    // All five no-LDC Standard bindings now have a proven preservation disposition.
    internal static ImmutableArray<IcCatalogIssue> BaselineIssues => [];

    internal static void AssertIssues(IEnumerable<IcCatalogIssue> expected, IEnumerable<IcCatalogIssue> actual)
    {
        Assert.Equal(OrderIssues(expected), OrderIssues(actual));
    }

    private static IcCatalogIssue[] OrderIssues(IEnumerable<IcCatalogIssue> issues)
    {
        return [.. issues.OrderBy(static issue => issue.Axes.IcId, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Axes.WorkflowId, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Axes.IcCountVariant, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Axes.MapVariant, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Code)];
    }

}
