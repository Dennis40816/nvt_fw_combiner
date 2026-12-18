using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>What a display node stands for.</summary>
public enum MemoryLayoutNodeKind
{
    /// <summary>Everything one input file or mapping contributes to the output.</summary>
    Input,
    /// <summary>A bank of the output; its children are the content placed in that bank.</summary>
    Bank,
    /// <summary>A region declared by the firmware map, or a planned write with its own identity.</summary>
    Region,
    /// <summary>Bytes of the parent that no named child describes. A gap is a real child, never an omission.</summary>
    Gap,
}

/// <summary>
/// One node of the output-layout display tree. Bars and rows are both drawn from
/// <see cref="Children"/>, so they cannot disagree about what exists.
/// </summary>
/// <remarks>
/// Invariants, enforced by the constructor:
/// <list type="bullet">
/// <item>Ranges are non-empty, ascending, disjoint and non-adjacent.</item>
/// <item>When a node has children, their ranges are disjoint and their union is exactly the node's ranges.</item>
/// <item>A gap has no declaration and no children.</item>
/// </list>
/// Display names and colors are not stored here. Presentation derives the name from the kind,
/// declaration and coverage, and derives the color from <see cref="File"/>.
/// </remarks>
public sealed class MemoryLayoutNode
{
    /// <summary>Creates a node and checks its invariants.</summary>
    public MemoryLayoutNode(
        string id,
        MemoryLayoutNodeKind kind,
        string addressSpaceId,
        IEnumerable<ByteRange> ranges,
        MemoryArtifactKind? file,
        string? sourceSlotId,
        FirmwareRegion? declaration,
        string? bankId,
        IEnumerable<MemoryLayoutSegment> coverage,
        IEnumerable<MemoryLayoutNode>? children = null,
        IEnumerable<MemoryLayoutEndFlag>? endFlags = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        Id = id;
        Kind = kind;
        AddressSpaceId = addressSpaceId;
        Ranges = Array.AsReadOnly([.. ranges]);
        File = file;
        SourceSlotId = sourceSlotId;
        Declaration = declaration;
        BankId = bankId;
        Coverage = Array.AsReadOnly([.. coverage]);
        Children = Array.AsReadOnly([.. children ?? []]);
        EndFlags = Array.AsReadOnly([.. endFlags ?? []]);

        if (Ranges.Count == 0 || Ranges.Any(static range => range.Length <= 0))
        {
            throw new ArgumentException("A layout node requires non-empty ranges.", nameof(ranges));
        }
        for (int i = 1; i < Ranges.Count; i++)
        {
            if (Ranges[i - 1].EndExclusive >= Ranges[i].Start)
            {
                throw new ArgumentException("Layout node ranges must be ascending, disjoint and non-adjacent.", nameof(ranges));
            }
        }
        if (kind == MemoryLayoutNodeKind.Gap && (declaration is not null || Children.Count > 0))
        {
            throw new ArgumentException("A gap has no declaration and no children.", nameof(kind));
        }
        if (Children.Count > 0 && !Merge(Children.SelectMany(static child => child.Ranges)).SequenceEqual(Ranges))
        {
            throw new ArgumentException("Children must tile their parent's ranges exactly.", nameof(children));
        }
        Length = Ranges.Sum(static range => range.Length);
    }

    /// <summary>Stable within one output layout, so selection and expansion survive a republish.</summary>
    public string Id { get; }
    /// <summary>What the node stands for.</summary>
    public MemoryLayoutNodeKind Kind { get; }
    /// <summary>Output address space of <see cref="Ranges"/>.</summary>
    public string AddressSpaceId { get; }
    /// <summary>Exact half-open output ranges. More than one when the content is discontiguous.</summary>
    public IReadOnlyList<ByteRange> Ranges { get; }
    /// <summary>Sum of the range lengths.</summary>
    public long Length { get; }
    /// <summary>File the bytes belong to, and the color identity. Null when no file owns them.</summary>
    public MemoryArtifactKind? File { get; }
    /// <summary>Authoring slot that supplies the bytes, when one does.</summary>
    public string? SourceSlotId { get; }
    /// <summary>Declared firmware region, or null for input roots, banks, gaps and undeclared writes.</summary>
    public FirmwareRegion? Declaration { get; }
    /// <summary>Bank that contains the node, when the output has banks.</summary>
    public string? BankId { get; }
    /// <summary>Final coverage inside <see cref="Ranges"/>, for facts and diagnostics. It never decides what is drawn.</summary>
    public IReadOnlyList<MemoryLayoutSegment> Coverage { get; }
    /// <summary>Display-only flags attached to this node, never additional children.</summary>
    public IReadOnlyList<MemoryLayoutEndFlag> EndFlags { get; }
    /// <summary>Next display level, in output address order. Empty for a leaf.</summary>
    public IReadOnlyList<MemoryLayoutNode> Children { get; }

    /// <summary>Sorts ranges and joins the ones that touch. Overlapping input is rejected.</summary>
    public static IReadOnlyList<ByteRange> Merge(IEnumerable<ByteRange> ranges)
    {
        var merged = new List<ByteRange>();
        foreach (ByteRange range in ranges.OrderBy(static range => range.Start))
        {
            if (merged.Count > 0 && merged[^1].EndExclusive > range.Start)
            {
                throw new ArgumentException("Layout ranges overlap.", nameof(ranges));
            }
            if (merged.Count > 0 && merged[^1].EndExclusive == range.Start)
            {
                merged[^1] = ByteRange.FromStartEndExclusive(merged[^1].Start, range.EndExclusive);
            }
            else
            {
                merged.Add(range);
            }
        }
        return merged.AsReadOnly();
    }
}
