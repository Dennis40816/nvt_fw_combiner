namespace NvtFwCombiner.Domain.Composition;

internal static class CanonicalPolicyValueRules
{
    internal static bool IsCanonicalId(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            value[0] is >= 'a' and <= 'z' &&
            value[^1] != '-' &&
            value.Where(static character => character != '-')
                .All(static character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9')) &&
            !value.Contains("--", StringComparison.Ordinal);
    }

    internal static string RequireCanonicalId(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return !IsCanonicalId(value)
            ? throw new ArgumentException("Identifier is not in canonical lowercase form.", parameterName)
            : value;
    }

    internal static string RequireIssueCode(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Length < 2 || value[0] is < 'A' or > 'Z' ||
            value.Skip(1).Any(static character =>
                character is not (>= 'A' and <= 'Z') and not (>= '0' and <= '9') and not '_')
            ? throw new ArgumentException("Value is not a canonical issue code.", parameterName)
            : value;
    }
}

/// <summary>Base value for one immutable canonical input length definition.</summary>
public abstract record InputLengthRequirementDefinition
{
    private protected InputLengthRequirementDefinition()
    {
    }
}

/// <summary>Requires the physical capacity selected during map resolution.</summary>
internal sealed record ResolvedMapCapacityInputLengthDefinition()
    : InputLengthRequirementDefinition;

/// <summary>Derives the immutable source snapshot from all compiled reads.</summary>
internal sealed record SourceViewCoverageInputLengthDefinition : InputLengthRequirementDefinition
{
    private readonly long[] _expectedOuterLengths;

    internal SourceViewCoverageInputLengthDefinition(
        IReadOnlyList<long>? expectedOuterLengths = null,
        string? unexpectedOuterLengthIssueCode = null)
    {
        DomainInvariant.Reject(
            expectedOuterLengths is not null && unexpectedOuterLengthIssueCode is null,
            "Expected outer lengths and their warning issue code must be declared together.");

        _expectedOuterLengths = expectedOuterLengths is null
            ? []
            : InputLengthPolicyLimits.SnapshotExpectedOuterLengths(
                expectedOuterLengths,
                nameof(expectedOuterLengths));
        if (unexpectedOuterLengthIssueCode is not null)
        {
            _ = CanonicalPolicyValueRules.RequireIssueCode(
                unexpectedOuterLengthIssueCode,
                nameof(unexpectedOuterLengthIssueCode));
        }

        ExpectedOuterLengths = Array.AsReadOnly(_expectedOuterLengths);
        UnexpectedOuterLengthIssueCode = unexpectedOuterLengthIssueCode;
    }

    internal IReadOnlyList<long> ExpectedOuterLengths { get; }

    internal string? UnexpectedOuterLengthIssueCode { get; }
}

/// <summary>Domain-owned canonical input-slot definition before map-dependent lowering.</summary>
internal sealed class CompositionInputSlotDefinition
{
    internal CompositionInputSlotDefinition(
        string slotId,
        string role,
        CompiledInputArtifactClass artifactClass,
        bool required,
        CompiledInputSlotCardinality cardinality,
        IEnumerable<string> acceptedExtensions,
        InputLengthRequirementDefinition lengthRequirement,
        CompiledInputNormalization normalization,
        string? notApplicableReason = null,
        bool validateCanonicalPolicy = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ClosedEnum.ThrowIfUndefined(artifactClass, "Unknown input artifact class.");
        ClosedEnum.ThrowIfUndefined(cardinality, "Unknown input slot cardinality.");

        ArgumentNullException.ThrowIfNull(lengthRequirement);
        ArgumentNullException.ThrowIfNull(normalization);
        ValidateArtifactPolicy(artifactClass, lengthRequirement, normalization);
        if (validateCanonicalPolicy)
        {
            ValidateCanonicalPolicy(lengthRequirement, normalization);
        }

        string[] acceptedExtensionsSnapshot = SnapshotExtensions(acceptedExtensions);
        if (notApplicableReason is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(notApplicableReason);
        }

        SlotId = validateCanonicalPolicy
            ? CanonicalPolicyValueRules.RequireCanonicalId(slotId, nameof(slotId))
            : slotId;
        Role = validateCanonicalPolicy
            ? CanonicalPolicyValueRules.RequireCanonicalId(role, nameof(role))
            : role;
        ArtifactClass = artifactClass;
        Required = required;
        Cardinality = cardinality;
        AcceptedExtensions = Array.AsReadOnly(acceptedExtensionsSnapshot);
        LengthRequirement = lengthRequirement;
        Normalization = normalization;
        NotApplicableReason = notApplicableReason;
    }

    internal string SlotId { get; }

    internal string Role { get; }

    internal CompiledInputArtifactClass ArtifactClass { get; }

    internal bool Required { get; }

    internal CompiledInputSlotCardinality Cardinality { get; }

    internal IReadOnlyList<string> AcceptedExtensions { get; }

    internal InputLengthRequirementDefinition LengthRequirement { get; }

    internal CompiledInputNormalization Normalization { get; }

    internal string? NotApplicableReason { get; }

    private static string[] SnapshotExtensions(IEnumerable<string> acceptedExtensions)
    {
        ArgumentNullException.ThrowIfNull(acceptedExtensions);
        string[] snapshot = [.. acceptedExtensions];
        DomainInvariant.Reject(
            snapshot.Length == 0 || snapshot.Any(static extension =>
            extension.Length < 2 || extension[0] != '.' ||
            extension.Skip(1).Any(static character => !char.IsAsciiLetterOrDigit(character))),
            "Accepted extensions must use canonical dot-prefixed alphanumeric form.",
            nameof(acceptedExtensions));

        DomainInvariant.Reject(
            snapshot.Distinct(StringComparer.Ordinal).Count() != snapshot.Length,
            "Accepted extensions must be ordinally unique.", nameof(acceptedExtensions));

        Array.Sort(snapshot, StringComparer.Ordinal);
        return snapshot;
    }

    private static void ValidateCanonicalPolicy(
        InputLengthRequirementDefinition lengthRequirement,
        CompiledInputNormalization normalization)
    {
        switch (lengthRequirement)
        {
            case SourceViewCoverageInputLengthDefinition sourceView:
                if (sourceView.UnexpectedOuterLengthIssueCode is { } unexpectedOuterLengthIssueCode)
                {
                    _ = CanonicalPolicyValueRules.RequireIssueCode(
                        unexpectedOuterLengthIssueCode,
                        nameof(unexpectedOuterLengthIssueCode));
                }
                break;
            case CompiledSourceViewCoverageInputLengthRequirement sourceView:
                if (sourceView.UnexpectedOuterLengthIssueCode is { } compiledOuterLengthIssueCode)
                {
                    _ = CanonicalPolicyValueRules.RequireIssueCode(
                        compiledOuterLengthIssueCode,
                        nameof(compiledOuterLengthIssueCode));
                }
                break;
            default:
                break;
        }

        switch (normalization)
        {
            case CompiledTruncateCtrlRamInputNormalization truncated:
                _ = CanonicalPolicyValueRules.RequireIssueCode(
                    truncated.WarningIssueCode,
                    nameof(truncated.WarningIssueCode));
                _ = CanonicalPolicyValueRules.RequireCanonicalId(
                    truncated.EvidenceRef,
                    nameof(truncated.EvidenceRef));
                break;
            default:
                break;
        }
    }

    private static void ValidateArtifactPolicy(
        CompiledInputArtifactClass artifactClass,
        InputLengthRequirementDefinition lengthRequirement,
        CompiledInputNormalization normalization)
    {
        DomainInvariant.Reject(
            artifactClass == CompiledInputArtifactClass.TpFirmware &&
            (!IsApprovedTpLengthRequirement(lengthRequirement) ||
             normalization is not CompiledNoInputNormalization),
            "TP firmware requires one approved unnormalized section or exact length rule.");

        DomainInvariant.Reject(
            artifactClass == CompiledInputArtifactClass.DpFirmware &&
            lengthRequirement is not (ResolvedMapCapacityInputLengthDefinition or
                CompiledExactResolvedMapCapacityInputLengthRequirement or
                SourceViewCoverageInputLengthDefinition or
                CompiledSourceViewCoverageInputLengthRequirement),
            "DP firmware requires an approved DP length rule.");

        DomainInvariant.Reject(
            artifactClass == CompiledInputArtifactClass.ReferenceImage &&
            (lengthRequirement is not (ResolvedMapCapacityInputLengthDefinition or
                 CompiledExactResolvedMapCapacityInputLengthRequirement) ||
             normalization is not CompiledNoInputNormalization),
            "Reference images require exact map capacity without normalization.");

        DomainInvariant.Reject(
            normalization is CompiledTruncateCtrlRamInputNormalization &&
            artifactClass != CompiledInputArtifactClass.CtrlRamReplacement,
            "CtrlRAM truncation requires a CtrlRAM replacement artifact.");

        DomainInvariant.Reject(
            (artifactClass is CompiledInputArtifactClass.ReferenceImage or
                CompiledInputArtifactClass.CtrlRamReplacement ||
             normalization is not CompiledNoInputNormalization) &&
            lengthRequirement is SourceViewCoverageInputLengthDefinition or
                CompiledSourceViewCoverageInputLengthRequirement,
            "Source-view coverage is restricted to unnormalized immutable section sources.");
    }

    private static bool IsApprovedTpLengthRequirement(InputLengthRequirementDefinition lengthRequirement)
    {
        return lengthRequirement is SourceViewCoverageInputLengthDefinition or
            CompiledSourceViewCoverageInputLengthRequirement or
            CompiledExactBytesInputLengthRequirement
        {
            Bytes: <= InputLengthPolicyLimits.MaximumTpFirmwareBytes,
        };
    }
}
