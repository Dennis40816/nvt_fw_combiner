// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>IC-owned bank assembly provenance without a synthetic bundle or family.</summary>
public sealed class IcReferenceBankCompilationContext : IReferenceBankCompilationContext
{
    internal IcReferenceBankCompilationContext(IcCompilationIdentity identity,
        CompiledComposition layout, FirmwareArtifactIdentity reference, CompositionPlan checkedPlan,
        IEnumerable<CompiledReferenceBank> banks, ByteRange localBankRange,
        BankReferenceFinalizationKind finalizationKind)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(checkedPlan);
        ClosedEnum.ThrowIfUndefined(finalizationKind, "Unknown bank finalization kind.");
        IcPhysicalMapCompilationContext physical = layout.V2Details.Provenance.Context as IcPhysicalMapCompilationContext ??
            throw new ArgumentException("IC bank assembly requires an IC layout.", nameof(layout));
        RequireSameSource(identity, physical.IcIdentity);
        DomainInvariant.Reject(physical.ModeId != ExperienceIds.AbMerge || physical.Geometry.CapacityBytes % 2 != 0 ||
            reference.LengthBytes != layout.Plan.OutputInitialization.Capacity,
            "IC bank assembly requires a two-bank AB layout.");
        CompiledReferenceBank[] snapshot = ImmutableReferenceSnapshot.CreateUnique(banks,
            static bank => bank.BankId, "Bank references require unique identifiers.",
            "Bank references require unique identifiers.", StringComparer.Ordinal);
        DomainInvariant.Reject(snapshot.Length is < 1 or > 2, "One or two local reference banks are required.");
        BankCapacityBytes = physical.Geometry.CapacityBytes / 2;
        DomainInvariant.Reject(localBankRange.EndExclusive > BankCapacityBytes,
            "Local reference range must remain inside a complete AB bank.");
        V2CompiledCompositionDetails localDefinition = snapshot[0].LocalComposition.V2Details;
        IPhysicalCompilationContext? localMap = localDefinition.Provenance.Context as IPhysicalCompilationContext;
        foreach (CompiledReferenceBank bank in snapshot)
        {
            V2CompilationContext local = bank.LocalComposition.V2Details.Provenance.Context;
            RequireSameSource(identity, local.IcIdentity);
            DomainInvariant.Reject(local is not IPhysicalCompilationContext localPhysical ||
                local.ModeId != ExperienceIds.CtrlRamReplace || localPhysical.BankReference is not null ||
                bank.LocalComposition.V2Details.ProfileId != localDefinition.ProfileId ||
                bank.LocalComposition.V2Details.ProfileVersion != localDefinition.ProfileVersion ||
                local.IcIdentity != localDefinition.Provenance.IcIdentity || localPhysical.MapId != localMap?.MapId ||
                localPhysical.Geometry.CapacityBytes != localBankRange.Length ||
                bank.BankId is not ("a-bank" or "b-bank") ||
                !bank.Reference.ArtifactId.StartsWith("ab-replace/", StringComparison.Ordinal) ||
                bank.Reference.LengthBytes != localBankRange.Length ||
                bank.OutputRange.Length != localBankRange.Length ||
                bank.OutputRange.EndExclusive > reference.LengthBytes ||
                bank.LocalComposition.Plan.OutputInitialization.Capacity != bank.Reference.LengthBytes,
                "IC bank reference, local composition and declared range must agree.");
        }
        DomainInvariant.Reject(snapshot.Select(static bank => bank.WorkspaceId).Distinct(StringComparer.Ordinal).Count() != snapshot.Length ||
            snapshot.Select(static bank => bank.Reference.ArtifactId).Distinct(StringComparer.Ordinal).Count() != snapshot.Length,
            "Bank workspaces and private references must be unique.");
        Array.Sort(snapshot, static (left, right) => StringComparer.Ordinal.Compare(left.BankId, right.BankId));
        DefinitionContentHash = CompiledComposition.CalculateIcBankDefinitionFingerprint(identity, layout,
            snapshot[0].LocalComposition, localBankRange, finalizationKind);
        DomainInvariant.Reject(snapshot.Any(bank => CompiledComposition.CalculateIcBankDefinitionFingerprint(identity,
            layout, bank.LocalComposition, localBankRange, finalizationKind) != DefinitionContentHash),
            "Every bank must retain the same exact local definition.");
        Identity = identity;
        LayoutComposition = layout;
        Reference = reference;
        CheckedPlan = checkedPlan;
        Banks = Array.AsReadOnly(snapshot);
        LocalBankRange = localBankRange;
        FinalizationKind = finalizationKind;
    }

    internal IcCompilationIdentity Identity { get; }
    /// <inheritdoc/>
    public CompiledComposition LayoutComposition { get; }
    /// <inheritdoc/>
    public FirmwareArtifactIdentity Reference { get; }
    /// <inheritdoc/>
    public IReadOnlyList<CompiledReferenceBank> Banks { get; }
    /// <inheritdoc/>
    public string DefinitionContentHash { get; }
    /// <inheritdoc/>
    public long BankCapacityBytes { get; }
    /// <inheritdoc/>
    public ByteRange LocalBankRange { get; }
    /// <inheritdoc/>
    public BankReferenceFinalizationKind FinalizationKind { get; }
    internal CompositionPlan CheckedPlan { get; }
    CompositionPlan IReferenceBankCompilationContext.CheckedPlan => CheckedPlan;

    internal void ValidatePhysicalContext(IcCompilationIdentity identity, string modeId, string mapId,
        FirmwareMapGeometry geometry, IReadOnlyList<IcPhysicalBankContext> banks, SourceEnvelopeExtent? sourceEnvelope,
        TopologySelection? topology, TopologyRequirement? topologyRequirement, FirmwareNvtEndFlagResolution endFlag)
    {
        IcPhysicalMapCompilationContext layout = (IcPhysicalMapCompilationContext)LayoutComposition.V2Details.Provenance.Context;
        DomainInvariant.Reject(identity != Identity || modeId != ExperienceIds.CtrlRamReplace ||
            mapId != layout.MapId || !ReferenceEquals(geometry, layout.Geometry) ||
            sourceEnvelope != layout.SourceEnvelope || topology != layout.TopologySelection ||
            topologyRequirement != layout.TopologyRequirement || endFlag != layout.NvtEndFlagResolution ||
            !banks.SequenceEqual(layout.Banks) ||
            banks.Count != 2 || banks.Any(bank => bank.Range.Length != BankCapacityBytes) ||
            Banks.Any(selected => !banks.Any(bank => bank.BankId == selected.BankId &&
                selected.OutputRange == new ByteRange(checked(bank.Range.Start + LocalBankRange.Start), LocalBankRange.Length))),
            "IC bank obligations must retain the exact layout and declared bank placement.");
    }

    private static void RequireSameSource(IcCompilationIdentity identity, IcCompilationIdentity? source)
    {
        DomainInvariant.Reject(source is null || identity.Tree != source.Tree ||
            identity.ReceiptSha256 != source.ReceiptSha256 || identity.MemberId != source.MemberId ||
            identity.UnitH3 != source.UnitH3,
            "Bank parents must belong to the same admitted IC source snapshot and member.");
    }
}
