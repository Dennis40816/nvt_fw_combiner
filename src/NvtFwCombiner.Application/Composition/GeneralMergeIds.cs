using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable identifiers for compiled Customized Merge authoring and Saved Rule admission.</summary>
public static class GeneralMergeIds
{
    /// <summary>Customized Merge target region that allows explicit output-image mappings.</summary>
    public const string OutputRegionId = "general-output";

    /// <summary>Saved Rule v2 binding token for the logical-output parent context.</summary>
    public const string LogicalOutputMapId = "logical-output";

    /// <summary>Reads workflow and logical profile IDs from saved rules and reports only.</summary>
    [return: NotNullIfNotNull(nameof(id))]
    public static string? ReadPersistedId(string? id)
    {
        const string previous = "general-merge";
        return id is not null &&
            (id == previous || id.EndsWith("-" + previous + "-logical-candidate", StringComparison.Ordinal))
            ? id.Replace(previous, ExperienceIds.GeneralMerge, StringComparison.Ordinal)
            : id;
    }

    /// <summary>Returns the stable ID for a one-based manual Customized Merge mapping ordinal.</summary>
    public static string MappingId(int ordinal)
    {
        return FormattableString.Invariant($"{ExperienceIds.GeneralMerge}-map-{ordinal}");
    }
}
