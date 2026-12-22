using System.Collections.Frozen;

namespace NvtFwCombiner.Domain.Firmware;

/// <summary>
/// NVT-END-FLAG-1113-01 migration inventory (ADR 0076, owner decision 35): the only firmware families whose layouts may
/// resolve without an NVT end-flag declaration. For them readers keep the existing compatibility behavior: the
/// profile's existing template locators and the existing whole-image compatibility read, unchanged and not newly
/// authorized. Every other family must declare its end flag or its readers fail closed. The inventory may only shrink
/// through an admitted change; when it is empty the compatibility state and the no-declaration reader overloads are
/// deleted in the same batch (enforced by NvtEndFlagDeclarationTests).
/// </summary>
public static class FirmwareNvtEndFlagMigration
{
    /// <summary>
    /// Retained V2 reader families, including fixed-layout declarations not yet retired with the V2 source.
    /// IC layouts declare their fixed end flags independently. Keep the V2 inventory until those readers are
    /// deleted: replacing their bounded template and compatibility reads with fixed locators changes refusals.
    /// </summary>
    public static IReadOnlySet<string> LegacyCompatibilityFamilyIds { get; } = new[]
    {
        // Retained V2 fixed-layout readers; remove with the retained source (fbk4 compatibility requirement).
        "nt51917-nt51927-nt51928-canonical-container",
        "nt51923-nt51926",
        "nt51923-ctrlram-replace",
        "nt51926-ctrlram-replace",
        "nt51927-ctrlram-replace",
        "nt51928-ctrlram-replace",

        // Count-derived Backup end, later item (decision 35).
        "nt51929-nt51932",
        "nt51929-ctrlram-replace",
        "nt51932-ctrlram-replace",
        "nt51919-nt51929-nt51932-ab-merge",
    }.ToFrozenSet(StringComparer.Ordinal);
}
