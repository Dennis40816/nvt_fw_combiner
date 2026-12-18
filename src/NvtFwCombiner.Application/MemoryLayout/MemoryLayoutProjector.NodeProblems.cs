using System.Collections.ObjectModel;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>An exact conflicting slice and the display node on the other side.</summary>
public sealed record MemoryLayoutNodeConflict(ByteRange Range, string OtherNodeId);

/// <summary>Worst published diagnostic and conflict intersections for one node.</summary>
public sealed record MemoryLayoutNodeProblems(MemoryDiagnosticSeverity Severity, IReadOnlyList<MemoryLayoutNodeConflict> Conflicts);

public static partial class MemoryLayoutProjector
{
    /// <summary>
    /// Joins existing diagnostics and optional admission conflicts to display identities.
    /// Admission conflicts are published separately by ProjectAdmissionConflicts, not stored on the snapshot.
    /// Every node is included; None and an empty conflict list mean no published problem applies.
    /// </summary>
    public static IReadOnlyDictionary<string, MemoryLayoutNodeProblems> FindNodeProblems(MemoryLayoutSnapshot layout,
        IReadOnlyList<MemoryLayoutNode> roots, IReadOnlyList<MemoryLayoutConflict>? conflicts = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(roots);
        var result = new Dictionary<string, MemoryLayoutNodeProblems>(StringComparer.Ordinal);
        foreach (MemoryLayoutNode root in roots)
        {
            foreach (MemoryLayoutNode node in root.Children.Prepend(root))
            {
                MemoryDiagnosticSeverity severity = node.Coverage.Select(static segment => segment.DiagnosticSeverity)
                    .Concat(layout.PendingItems.Where(item => item.SlotId == node.SourceSlotId).Select(static item => item.DiagnosticSeverity))
                    .DefaultIfEmpty().Max();
                var intersections = new List<MemoryLayoutNodeConflict>();
                foreach (MemoryLayoutConflict conflict in conflicts ?? [])
                {
                    if (!Involves(root, conflict)) { continue; }
                    foreach (MemoryLayoutNode otherRoot in roots.Where(other => other.Id != root.Id && Involves(other, conflict)))
                    {
                        foreach (MemoryLayoutNode other in otherRoot.Children.Count == 0 ? [otherRoot] : otherRoot.Children)
                        {
                            foreach (ByteRange range in node.Ranges.SelectMany(range => other.Ranges
                                .Select(otherRange => range.Intersect(otherRange)).OfType<ByteRange>())
                                .Select(range => range.Intersect(conflict.Range)).OfType<ByteRange>())
                            {
                                intersections.Add(new(range, other.Id));
                            }
                        }
                    }
                    // A rejected draft's other mapping may have no node in the accepted layout.
                    if (node.Ranges.Any(range => range.Overlaps(conflict.Range))) { severity = MemoryDiagnosticSeverity.Error; }
                }
                result.Add(node.Id, new(severity, Array.AsReadOnly(intersections.Distinct().ToArray())));
            }
        }
        return new ReadOnlyDictionary<string, MemoryLayoutNodeProblems>(result);

        bool Involves(MemoryLayoutNode node, MemoryLayoutConflict conflict)
        {
            return conflict.MappingIds.Contains(node.SourceSlotId, StringComparer.Ordinal) ||
            layout.OutputWrites.Values.Any(write => write.SourceSlotId == node.SourceSlotId &&
                conflict.MappingIds.Contains(write.OperationId, StringComparer.Ordinal));
        }
    }
}
