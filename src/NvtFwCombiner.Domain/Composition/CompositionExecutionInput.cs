using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Provides immutable address-space bytes for one execution request.</summary>
public sealed class CompositionExecutionInput
{
    private readonly Dictionary<string, byte[]> _addressSpaceBytes = new(StringComparer.Ordinal);

    private CompositionExecutionInput(DateTimeOffset? startedAtLocal)
    {
        StartedAtLocal = startedAtLocal;
    }

    /// <summary>Creates an execution input by cloning every supplied buffer.</summary>
    public CompositionExecutionInput(IReadOnlyDictionary<string, byte[]> addressSpaceBytes, DateTimeOffset? startedAtLocal = null)
        : this(startedAtLocal)
    {
        ArgumentNullException.ThrowIfNull(addressSpaceBytes);
        foreach (KeyValuePair<string, byte[]> item in addressSpaceBytes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Key);
            ArgumentNullException.ThrowIfNull(item.Value);
            _addressSpaceBytes.Add(item.Key, [.. item.Value]);
        }
    }

    /// <summary>Snapshots the bindings while sharing the immutable contents of each address space.</summary>
    public static CompositionExecutionInput FromImmutableBuffers(
        IEnumerable<(string AddressSpaceId, ImmutableArray<byte> Bytes)> buffers, DateTimeOffset? startedAtLocal)
    {
        ArgumentNullException.ThrowIfNull(buffers);
        CompositionExecutionInput input = new(startedAtLocal);
        foreach ((string id, ImmutableArray<byte> bytes) in buffers)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            byte[]? buffer = ImmutableCollectionsMarshal.AsArray(bytes);
            ArgumentNullException.ThrowIfNull(buffer);
            input._addressSpaceBytes.Add(id, buffer);
        }
        return input;
    }

    internal IEnumerable<string> AddressSpaceIds => _addressSpaceBytes.Keys.Order(StringComparer.Ordinal);

    /// <summary>The run's single captured local instant, shared with output naming.</summary>
    public DateTimeOffset? StartedAtLocal { get; }

    internal bool TryGetImmutableBuffer(string addressSpaceId, out byte[] bytes)
    {
        bool found = _addressSpaceBytes.TryGetValue(addressSpaceId, out byte[]? buffer);
        bytes = buffer ?? [];
        return found;
    }
}
