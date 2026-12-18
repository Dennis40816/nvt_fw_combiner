// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// ICs added after the V2 freeze, matching ICS_WITHOUT_V2 in scripts/ic_files_metadata_envelopes.py.
/// They have no frozen V2 data and support Standard Merge only, so comparisons with frozen data leave them out.
/// </summary>
internal static class IcsWithoutV2
{
    internal static IReadOnlySet<string> Ids { get; } = new HashSet<string>(StringComparer.Ordinal) { "NT51928BT" };
}
