// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Availability on one IC. User overrides are currently disabled.</summary>
public sealed record FeatureState(FeatureDefinition Definition, bool Enabled, bool DisabledByUser);
