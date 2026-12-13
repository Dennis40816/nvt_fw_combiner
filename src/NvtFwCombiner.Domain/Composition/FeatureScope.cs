// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Places where a customization applies within an existing workflow.</summary>
[Flags]
public enum FeatureScope
{
    /// <summary>No processing stage.</summary>
    None = 0,
    /// <summary>Inspect source files.</summary>
    Input = 1,
    /// <summary>Compile the composition plan.</summary>
    Plan = 2,
    /// <summary>Prepare a delivered FlashCode.</summary>
    FlashOutput = 4,
    /// <summary>Present firmware facts.</summary>
    Display = 8,
    /// <summary>Edit supported configuration values.</summary>
    Settings = 16,
    /// <summary>Render the output name.</summary>
    Naming = 32,
}
