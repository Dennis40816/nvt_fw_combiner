namespace NvtFwCombiner.Domain.Firmware;

/// <summary>One immutable typed fact decoded from an exact metadata field source.</summary>
public sealed record FirmwareDecodedMetadataFact
{
    internal FirmwareDecodedMetadataFact(
        string artifactBindingId,
        string metadataStructureId,
        string fieldId,
        FirmwareMetadataValue value)
    {
        ArtifactBindingId = RequiredValue.NotBlank(artifactBindingId);
        MetadataStructureId = RequiredValue.NotBlank(metadataStructureId);
        FieldId = RequiredValue.NotBlank(fieldId);
        Value = RequiredValue.NotNull(value);
    }

    /// <summary>Exact runtime artifact binding used to decode this fact.</summary>
    public string ArtifactBindingId { get; }

    /// <summary>Family-global metadata structure identifier.</summary>
    public string MetadataStructureId { get; }

    /// <summary>Field identifier unique inside the metadata structure.</summary>
    public string FieldId { get; }

    /// <summary>Closed typed value decoded from the declared field carrier.</summary>
    public FirmwareMetadataValue Value { get; }
}

/// <summary>Evaluated result of one canonical metadata field relation.</summary>
public sealed record FirmwareDecodedMetadataRelation
{
    internal FirmwareDecodedMetadataRelation(
        string relationId,
        FirmwareMetadataFieldRelationKind kind,
        string sourceFieldId,
        string relatedFieldId,
        bool isSatisfied)
    {
        RelationId = RequiredValue.NotBlank(relationId);
        ClosedEnum.ThrowIfUndefined(kind, "Unknown metadata relation kind.");

        SourceFieldId = RequiredValue.NotBlank(sourceFieldId);
        RelatedFieldId = RequiredValue.NotBlank(relatedFieldId);
        Kind = kind;
        IsSatisfied = isSatisfied;
    }

    /// <summary>Canonical relation identifier.</summary>
    public string RelationId { get; }

    /// <summary>Closed relation kind.</summary>
    public FirmwareMetadataFieldRelationKind Kind { get; }

    /// <summary>Canonical source-field identifier.</summary>
    public string SourceFieldId { get; }

    /// <summary>Canonical related-field identifier.</summary>
    public string RelatedFieldId { get; }

    /// <summary>Whether the decoded values satisfy the declared relation.</summary>
    public bool IsSatisfied { get; }
}

/// <summary>Atomic successful decode of one exact firmware metadata structure slice.</summary>
public sealed class FirmwareDecodedMetadataStructure
{
    private readonly Dictionary<string, FirmwareMetadataValue> _values;

    internal FirmwareDecodedMetadataStructure(
        string artifactBindingId,
        string metadataStructureId,
        IEnumerable<FirmwareDecodedMetadataFact> facts,
        IEnumerable<FirmwareDecodedMetadataRelation>? relations = null)
    {
        ArtifactBindingId = RequiredValue.NotBlank(artifactBindingId);
        MetadataStructureId = RequiredValue.NotBlank(metadataStructureId);
        FirmwareDecodedMetadataFact[] snapshot = Composition.ImmutableReferenceSnapshot.Create(
            facts,
            "Decoded metadata structures cannot contain null facts.");

        DomainInvariant.Reject(
            snapshot.Any(fact =>
            !StringComparer.Ordinal.Equals(fact.ArtifactBindingId, artifactBindingId) ||
            !StringComparer.Ordinal.Equals(fact.MetadataStructureId, metadataStructureId)),
            "Decoded metadata fact identity must match its structure.", nameof(facts));

        _values = new Dictionary<string, FirmwareMetadataValue>(snapshot.Length, StringComparer.Ordinal);
        foreach (FirmwareDecodedMetadataFact fact in snapshot)
        {
            DomainInvariant.Reject(!_values.TryAdd(fact.FieldId, fact.Value),
                "Decoded metadata field ids must be ordinally unique.", nameof(facts));
        }

        FirmwareDecodedMetadataRelation[] relationSnapshot = Composition.ImmutableReferenceSnapshot.Create(
            relations ?? [],
            "Decoded metadata structures cannot contain null relations.");
        DomainInvariant.Reject(
            relationSnapshot.Select(static relation => relation.RelationId)
            .Distinct(StringComparer.Ordinal).Count() != relationSnapshot.Length,
            "Decoded metadata relation ids must be ordinally unique.", nameof(relations));

        Facts = Array.AsReadOnly(snapshot);
        Relations = Array.AsReadOnly(relationSnapshot);
    }

    /// <summary>Exact runtime artifact binding used by the structure.</summary>
    public string ArtifactBindingId { get; }

    /// <summary>Family-global metadata structure identifier.</summary>
    public string MetadataStructureId { get; }

    /// <summary>Decoded facts in the declaration's canonical field order.</summary>
    public IReadOnlyList<FirmwareDecodedMetadataFact> Facts { get; }

    /// <summary>Evaluated relation results in canonical relation-id order.</summary>
    public IReadOnlyList<FirmwareDecodedMetadataRelation> Relations { get; }

    internal FirmwareMetadataValue this[string fieldId] => _values[fieldId];

    /// <summary>Reads an unsigned fact only when it fits a single byte.</summary>
    public bool TryReadByte(string fieldId, out byte value)
    {
        if (_values.GetValueOrDefault(fieldId) is
            {
                Kind: FirmwareMetadataValueKind.UnsignedInteger,
                UnsignedIntegerValue: { } number
            } && number <= byte.MaxValue)
        {
            value = (byte)number;
            return true;
        }
        value = 0;
        return false;
    }

    /// <summary>Reads an unsigned fact only when it fits a 16-bit value.</summary>
    public bool TryReadUInt16(string fieldId, out ushort value)
    {
        if (_values.GetValueOrDefault(fieldId) is
            {
                Kind: FirmwareMetadataValueKind.UnsignedInteger,
                UnsignedIntegerValue: { } number
            } && number <= ushort.MaxValue)
        {
            value = (ushort)number;
            return true;
        }
        value = 0;
        return false;
    }

    /// <summary>Reads the exact bytes of a raw field with the required width.</summary>
    public bool TryReadBytes(string fieldId, int length, out ReadOnlySpan<byte> bytes)
    {
        if (_values.GetValueOrDefault(fieldId) is { Kind: FirmwareMetadataValueKind.Bytes, BytesValue: { } raw } &&
            raw.Length == length)
        {
            bytes = raw.Bytes;
            return true;
        }
        bytes = [];
        return false;
    }
}
