using System.Text.Json.Serialization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Path-free, compiler-owned evidence for one input issue retained by Preview and Build reports.</summary>
public sealed partial record InputDiagnosticEvidence
{
    /// <summary>Creates immutable evidence without retaining source paths or source content.</summary>
    public InputDiagnosticEvidence(
        string addressSpaceId,
        long? actualLength,
        long? requiredEndExclusive,
        ByteRange? sourceRange,
        byte? repeatedByte,
        IEnumerable<long>? allowedLengths = null)
    {
        AddressSpaceId = CompositionSummaryValue.NotBlank(addressSpaceId, nameof(addressSpaceId));
        if (actualLength is { } actual)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(actual, nameof(actualLength));
        }

        if (requiredEndExclusive is { } required)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(required, nameof(requiredEndExclusive));
        }

        if (sourceRange is { Length: <= 0 })
        {
            throw new ArgumentOutOfRangeException(nameof(sourceRange));
        }

        if (repeatedByte.HasValue && !sourceRange.HasValue)
        {
            throw new ArgumentException(
                "A repeated-byte diagnostic requires its exact declared source range.",
                nameof(repeatedByte));
        }

        if (allowedLengths is not null && actualLength is null)
        {
            throw new ArgumentException(
                "Allowed lengths require an observed actual length.", nameof(allowedLengths));
        }

        long[]? allowed = allowedLengths is null ? null : [.. allowedLengths.Order()];
        if (allowed is { Length: 0 } || allowed?.Any(static length => length <= 0) == true ||
            allowed?.Distinct().Count() != allowed?.Length)
        {
            throw new ArgumentException(
                "Allowed lengths must be a nonempty set of unique positive lengths.", nameof(allowedLengths));
        }

        if (actualLength is null && requiredEndExclusive is null &&
            sourceRange is null && repeatedByte is null)
        {
            throw new ArgumentException("Input diagnostic evidence must contain one fact.", nameof(actualLength));
        }

        ActualLength = actualLength;
        RequiredEndExclusive = requiredEndExclusive;
        SourceRange = sourceRange;
        RepeatedByte = repeatedByte;
        AllowedLengths = allowed is null ? null : Array.AsReadOnly(allowed);
    }

    /// <summary>Compiler-declared immutable input address space.</summary>
    public string AddressSpaceId { get; }

    /// <summary>Observed source length when the finding depends on coverage.</summary>
    public long? ActualLength { get; }

    /// <summary>Required half-open end when the finding depends on source coverage.</summary>
    public long? RequiredEndExclusive { get; }

    /// <summary>Exact compiler-declared half-open range when one exists.</summary>
    public ByteRange? SourceRange { get; }

    /// <summary>One repeated byte observed in <see cref="SourceRange"/>, never source contents.</summary>
    public byte? RepeatedByte { get; }

    /// <summary>
    /// Compiler-declared closed set of the exact lengths accepted for the address space on the selected
    /// CtrlRAM route (IC, IC Count selection and branch), ascending. It does not cover another route. It is
    /// present only when that set is complete for the route, for example a route without a reference
    /// envelope; otherwise null.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<long>? AllowedLengths { get; }

    /// <summary>Compares every fact; the allowed-length list is compared by sequence.</summary>
    public bool Equals(InputDiagnosticEvidence? other)
    {
        return other is not null &&
            AddressSpaceId == other.AddressSpaceId &&
            ActualLength == other.ActualLength &&
            RequiredEndExclusive == other.RequiredEndExclusive &&
            SourceRange == other.SourceRange &&
            RepeatedByte == other.RepeatedByte &&
            (AllowedLengths is null ? other.AllowedLengths is null :
                other.AllowedLengths is not null && AllowedLengths.SequenceEqual(other.AllowedLengths));
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(AddressSpaceId);
        hash.Add(ActualLength);
        hash.Add(RequiredEndExclusive);
        hash.Add(SourceRange);
        hash.Add(RepeatedByte);
        foreach (long length in AllowedLengths ?? [])
        {
            hash.Add(length);
        }

        return hash.ToHashCode();
    }
}

/// <summary>One input diagnostic bound by index to the final report issue list.</summary>
public sealed record InputDiagnosticSummary
{
    /// <summary>Creates one report entry with an unambiguous final issue index.</summary>
    public InputDiagnosticSummary(int issueIndex, string slotId, InputDiagnosticEvidence evidence)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(issueIndex);

        IssueIndex = issueIndex;
        SlotId = CompositionSummaryValue.NotBlank(slotId, nameof(slotId));
        ArgumentNullException.ThrowIfNull(evidence);
        Evidence = evidence;
    }

    /// <summary>Zero-based index into the same report's final <c>Issues</c> collection.</summary>
    public int IssueIndex { get; }

    /// <summary>Compiler-declared input slot associated with the issue.</summary>
    public string SlotId { get; }

    /// <summary>Immutable path-free diagnostic evidence.</summary>
    public InputDiagnosticEvidence Evidence { get; }
}
