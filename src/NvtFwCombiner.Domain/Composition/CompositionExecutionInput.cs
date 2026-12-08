namespace NvtFwCombiner.Domain.Composition;

/// <summary>Provides caller-owned address-space bytes for one execution request.</summary>
public sealed class CompositionExecutionInput
{
    private readonly Dictionary<string, byte[]> _addressSpaceBytes;

    /// <summary>Creates an execution input by cloning every supplied buffer.</summary>
    public CompositionExecutionInput(IReadOnlyDictionary<string, byte[]> addressSpaceBytes, DateTimeOffset? startedAtLocal = null)
    {
        ArgumentNullException.ThrowIfNull(addressSpaceBytes);
        StartedAtLocal = startedAtLocal;

        _addressSpaceBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, byte[]> item in addressSpaceBytes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Key);
            ArgumentNullException.ThrowIfNull(item.Value);
            _addressSpaceBytes.Add(item.Key, [.. item.Value]);
        }

        string[] addressSpaceIds = [.. _addressSpaceBytes.Keys];
        Array.Sort(addressSpaceIds, StringComparer.Ordinal);
        AddressSpaceIds = Array.AsReadOnly(addressSpaceIds);
    }

    internal IReadOnlyList<string> AddressSpaceIds { get; }

    /// <summary>The run's single captured local instant, shared with output naming.</summary>
    public DateTimeOffset? StartedAtLocal { get; }

    internal bool TryGetImmutableBuffer(string addressSpaceId, out byte[] bytes)
    {
        bool found = _addressSpaceBytes.TryGetValue(addressSpaceId, out byte[]? buffer);
        bytes = buffer ?? [];
        return found;
    }
}
