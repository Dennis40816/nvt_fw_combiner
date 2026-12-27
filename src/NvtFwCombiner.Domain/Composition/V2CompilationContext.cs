namespace NvtFwCombiner.Domain.Composition;

/// <summary>Closed physical-versus-logical provenance context retained by a V2 compiled artifact.</summary>
public enum V2CompilationContextKind
{
    /// <inheritdoc/>
    ResolvedMap,
    /// <inheritdoc/>
    LogicalOutput,
    /// <inheritdoc/>
    RuntimeReferenceReplace,
}

/// <summary>Exact family and member context used to establish a profile-bundle-v2 artifact.</summary>
public abstract class V2CompilationContext
{
    private readonly string? _familyContentHash;

    /// <summary>Creates a checked exact compilation context.</summary>
    protected V2CompilationContext(
        string familyId,
        string familyVersion,
        string familyContentHash,
        string memberId,
        string modeId)
    {
        FamilyId = RequiredValue.NotBlank(familyId);
        FamilyVersion = RequiredValue.NotBlank(familyVersion);
        MemberId = RequiredValue.NotBlank(memberId);
        ModeId = RequiredValue.NotBlank(modeId);
        _ = CanonicalSha256.Require(familyContentHash, nameof(familyContentHash));

        _familyContentHash = familyContentHash;
    }

    /// <summary>Creates an IC context without inventing a firmware family identity.</summary>
    private protected V2CompilationContext(IcCompilationIdentity identity, string modeId)
    {
        ArgumentNullException.ThrowIfNull(identity);
        IcIdentity = identity;
        MemberId = identity.MemberId;
        ModeId = RequiredValue.NotBlank(modeId);
    }

    /// <summary>Exact IC closure, or null for a firmware-family-backed context.</summary>
    public IcCompilationIdentity? IcIdentity { get; }

    /// <summary>Checks a legacy family identity without treating IC H3 as a family hash.</summary>
    public bool MatchesFamilyContentHash(string contentHash)
    {
        return IcIdentity is null && StringComparer.Ordinal.Equals(_familyContentHash, contentHash);
    }

    /// <summary>Compilation purpose without any source identity claim.</summary>
    public CompositionContextFacts ContractFacts => new(
        this switch
        {
            IcPhysicalMapCompilationContext ic => ic.ModeId is ExperienceIds.CtrlRamReplace
                ? V2CompilationContextKind.RuntimeReferenceReplace : V2CompilationContextKind.ResolvedMap,
            LogicalOutputV2CompilationContext => V2CompilationContextKind.LogicalOutput,
            _ => throw new InvalidOperationException("Unknown compilation context."),
        }, ModeId);

    /// <summary>Exact trusted firmware family identifier.</summary>
    public string FamilyId => field ?? throw new InvalidOperationException("IC context has no firmware family identity.");

    /// <summary>Exact trusted firmware family version.</summary>
    public string FamilyVersion => field ?? throw new InvalidOperationException("IC context has no firmware family version.");

    /// <summary>Exact trusted firmware family content hash.</summary>
    public string FamilyContentHash => _familyContentHash ?? throw new InvalidOperationException("IC context has no firmware family hash.");

    /// <summary>Effective member selected for this artifact.</summary>
    public string MemberId { get; }

    /// <summary>Profile experience mode established at compilation.</summary>
    public string ModeId { get; }
}

/// <summary>Captured source and output extents with their explicitly declared canonical layout template.</summary>
public sealed class SourceEnvelopeExtent
{
    internal SourceEnvelopeExtent(
        string sourceSlotId,
        string rootRegionId,
        string layoutTemplateMapId,
        long layoutTemplateCapacity,
        long actualOutputLength,
        IReadOnlyList<long> expectedOuterLengths,
        string unexpectedLengthIssueCode,
        long? actualSourceLength = null)
    {
        SourceSlotId = RequiredValue.NotBlank(sourceSlotId);
        RootRegionId = RequiredValue.NotBlank(rootRegionId);
        LayoutTemplateMapId = RequiredValue.NotBlank(layoutTemplateMapId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(layoutTemplateCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actualOutputLength);
        LayoutTemplateCapacity = layoutTemplateCapacity;
        ActualOutputLength = actualOutputLength;
        ActualSourceLength = actualSourceLength ?? actualOutputLength;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ActualSourceLength, nameof(actualSourceLength));
        DomainInvariant.Reject(ActualSourceLength > ActualOutputLength,
            "The captured source cannot extend beyond its output envelope.", nameof(actualSourceLength));
        ExpectedOuterLengths = Array.AsReadOnly(InputLengthPolicyLimits.SnapshotExpectedOuterLengths(
            expectedOuterLengths, nameof(expectedOuterLengths)));
        UnexpectedLengthIssueCode = RequiredValue.NotBlank(unexpectedLengthIssueCode);
    }

    /// <summary>One profile-bound immutable DP slot.</summary>
    public string SourceSlotId { get; }
    /// <summary>
    /// Top-level region identity used only as the layout-template anchor: the canonical full-container root of a
    /// profile-bound DP envelope, or, for a runtime reference-replace envelope, the top-level region at offset
    /// zero of a template whose top-level regions tile <c>[0, LayoutTemplateCapacity)</c>.
    /// </summary>
    public string RootRegionId { get; }
    /// <summary>Explicit profile-declared map identity used for layout facts.</summary>
    public string LayoutTemplateMapId { get; }
    /// <summary>Physical template capacity, not actual output capacity.</summary>
    public long LayoutTemplateCapacity { get; }
    /// <summary>Exact captured immutable source length, independent of other selected inputs.</summary>
    public long ActualSourceLength { get; }
    /// <summary>Compiled output length, which can include longer selected inputs.</summary>
    public long ActualOutputLength { get; }
    /// <summary>Advisory, non-filtering standard outer lengths.</summary>
    public IReadOnlyList<long> ExpectedOuterLengths { get; }
    /// <summary>Existing engine warning code for a nonstandard exact DP length.</summary>
    public string UnexpectedLengthIssueCode { get; }
}

/// <summary>Context for a General Merge logical output that intentionally makes no physical map claim.</summary>
public sealed class LogicalOutputV2CompilationContext : V2CompilationContext
{
    internal LogicalOutputV2CompilationContext(IcCompilationIdentity identity)
        : base(identity, ExperienceIds.GeneralMerge)
    {
    }

    internal LogicalOutputV2CompilationContext(
        string familyId,
        string familyVersion,
        string familyContentHash,
        string memberId)
        : base(
            familyId,
            familyVersion,
            familyContentHash,
            memberId,
            ExperienceIds.GeneralMerge)
    {
    }
}
