// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json.Serialization;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal sealed partial record ReleaseManifestDocument
{
    /// <summary>Retains exact receipt custody without changing historical manifest serialization.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EmbeddedIcReceiptSha256 { get; init; }
}
