// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>One catalog declaration. A null default denotes a required feature.</summary>
public sealed record FeatureDefinition(
    string Id,
    string Owner,
    FeatureScope Scopes,
    ImmutableArray<string> Ics,
    bool? DefaultEnabled,
    ImmutableDictionary<string, bool> ByIc,
    InxFooterPolicy? Footer = null);
