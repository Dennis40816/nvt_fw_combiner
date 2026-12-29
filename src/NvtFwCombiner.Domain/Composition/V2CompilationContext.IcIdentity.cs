// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Identity of the admitted immutable IC baseline; never a support decision.</summary>
public sealed record IcTreeSourceIdentity
{
    /// <summary>Creates a checked IC baseline identity.</summary>
    public IcTreeSourceIdentity(string treeDigest, int fileCount, int schemaVersion)
    {
        TreeDigest = CanonicalSha256.Require(treeDigest, nameof(treeDigest));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fileCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(schemaVersion);
        FileCount = fileCount;
        SchemaVersion = schemaVersion;
    }

    /// <summary>Normalized H3 of the complete admitted tree.</summary>
    public string TreeDigest { get; }
    /// <summary>Closed receipt inventory size.</summary>
    public int FileCount { get; }
    /// <summary>Admitted IC schema version.</summary>
    public int SchemaVersion { get; }
}

/// <summary>Admitted IC tree, source document and per-IC dependency closure.</summary>
public sealed record IcSourceReceipt
{
    internal IcSourceReceipt(string receiptSha256, IcTreeSourceIdentity tree,
        string sourcePath, string sourceH1, string unitH3)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ReceiptSha256 = CanonicalSha256.Require(receiptSha256, nameof(receiptSha256));
        SourceH1 = CanonicalSha256.Require(sourceH1, nameof(sourceH1));
        UnitH3 = CanonicalSha256.Require(unitH3, nameof(unitH3));
        SourcePath = RequiredValue.NotBlank(sourcePath);
        DomainInvariant.Reject(sourcePath.StartsWith('/') || sourcePath.Contains('\\') ||
            sourcePath.Contains(':') ||
            sourcePath.Split('/').Any(static part => part is "" or "." or ".."),
            "An IC document identity requires a relative canonical source path.",
            nameof(sourcePath));
        Tree = tree;
    }

    /// <summary>SHA-256 of the exact admitted embedded receipt bytes.</summary>
    public string ReceiptSha256 { get; }
    /// <summary>Normalized tree identity, distinct from the receipt digest.</summary>
    public IcTreeSourceIdentity Tree { get; }
    /// <summary>Canonical relative IC document path.</summary>
    public string SourcePath { get; }
    /// <summary>Normalized H1 of that exact IC document.</summary>
    public string SourceH1 { get; }
    /// <summary>Per-IC H3 over its complete dependency closure.</summary>
    public string UnitH3 { get; }
}

/// <summary>Source receipt and declarations selected for one IC compilation.</summary>
public sealed record IcCompilationIdentity
{
    internal IcCompilationIdentity(IcSourceReceipt receipt, string bindingId, string ruleId,
        string planId, string namingId, string layoutId, string memberId)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        Receipt = receipt;
        BindingId = RequiredValue.NotBlank(bindingId);
        RuleId = RequiredValue.NotBlank(ruleId);
        PlanId = RequiredValue.NotBlank(planId);
        NamingId = RequiredValue.NotBlank(namingId);
        LayoutId = RequiredValue.NotBlank(layoutId);
        MemberId = RequiredValue.NotBlank(memberId);
    }

    /// <summary>Admitted files used by the selection.</summary>
    public IcSourceReceipt Receipt { get; }
    /// <summary>Selected binding declaration.</summary>
    public string BindingId { get; }
    /// <summary>Selected rule declaration.</summary>
    public string RuleId { get; }
    /// <summary>Selected plan declaration.</summary>
    public string PlanId { get; }
    /// <summary>Selected naming declaration.</summary>
    public string NamingId { get; }
    /// <summary>Exact selected layout.</summary>
    public string LayoutId { get; }
    /// <summary>Explicit IC member, including members sharing one document.</summary>
    public string MemberId { get; }
    // The observed LDC selection can differ from the publication template.
    internal long? ObservedTpCount { get; init; }

    /// <summary>Compares the receipt hash, tree and member closure across selections.</summary>
    public bool HasSameSourceSnapshot(IcCompilationIdentity? other)
    {
        return other is not null && MemberId == other.MemberId &&
            Receipt.ReceiptSha256 == other.Receipt.ReceiptSha256 &&
            Receipt.Tree == other.Receipt.Tree && Receipt.UnitH3 == other.Receipt.UnitH3;
    }
}

public sealed partial class V2CompilationProvenance
{
    internal V2CompilationProvenance(IcCompilationIdentity identity, V2CompilationContext context,
        CompiledProfilePromotion promotion, IEnumerable<string> profileEvidenceRefs,
        IEnumerable<CompiledValidationRequirement> validationRequirements,
        IEnumerable<FirmwareMapFactBinding<FirmwareCapabilityFact>> requiredCapabilities)
        : this(null, null, identity ?? throw new ArgumentNullException(nameof(identity)), context,
            promotion, profileEvidenceRefs, validationRequirements, requiredCapabilities)
    {
    }

    /// <summary>True IC source identity, absent for bundle-backed compilations.</summary>
    public IcCompilationIdentity? IcIdentity { get; }

    /// <summary>Active definition closure; IC H3 is never exposed as a bundle hash.</summary>
    public string DefinitionContentHash => IcIdentity is null ? Bundle.ContentHash :
        (Context as IPhysicalCompilationContext)?.BankReference?.DefinitionContentHash ??
        IcIdentity.Receipt.UnitH3;
}
