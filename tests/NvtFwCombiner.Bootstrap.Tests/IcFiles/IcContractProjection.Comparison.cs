// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed record IcContractProjectionComparisonResult(
    ImmutableArray<PlanDifference> Differences, ImmutableArray<IcFileError> Blockers)
{
    internal ImmutableArray<string> UsedAliases { get; init; } = [];
}
