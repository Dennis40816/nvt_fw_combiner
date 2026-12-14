namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable identifiers for compiled General Merge authoring and Saved Rule admission.</summary>
public static class GeneralMergeIds
{
    /// <summary>General Merge target region that allows explicit output-image mappings.</summary>
    public const string OutputRegionId = "general-output";

    /// <summary>Saved Rule v2 binding token for the logical-output parent context.</summary>
    public const string LogicalOutputMapId = "logical-output";

    /// <summary>Returns the stable ID for a one-based manual General Merge mapping ordinal.</summary>
    public static string MappingId(int ordinal)
    {
        return FormattableString.Invariant($"general-merge-map-{ordinal}");
    }
}
