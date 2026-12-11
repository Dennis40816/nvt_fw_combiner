// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static IcFileResult<CompiledComposition> ProjectReferenceBankComposition(IcRuleSelection selection,
        IcCompiledRulePlan compiled, IcCompilationIdentity identity, IcPublishedProfile layoutProfile,
        CompiledComposition layout, FirmwareArtifactPayload reference, ImmutableArray<CompiledReferenceBank> banks,
        string profileId, string profileVersion)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(layoutProfile);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(reference);
        return Capture<CompiledComposition>(selection, () =>
        {
            if (layout.V2Details.Provenance.Context is not IcPhysicalMapCompilationContext physical || banks.IsDefaultOrEmpty)
            {
                return Missing<CompiledComposition>(selection, "Context.ReferenceBanks.Layout", "an IC layout and local compositions are required");
            }
            long[] capacities = [.. banks.Select(static bank => bank.Reference.LengthBytes).Distinct()];
            if (capacities is not [long capacity])
            {
                return Missing<CompiledComposition>(selection, "Context.ReferenceBanks.LocalRange", "local prefix capacities must agree");
            }
            BankReferenceFinalizationKind finalization = selection.Layout.BankProcessing.Any(static bank =>
                bank.AddressRebases.Any(static rebase => !rebase.Restore))
                ? BankReferenceFinalizationKind.RunAbHeaderProcessor : BankReferenceFinalizationKind.RestoreAddresses;
            IcFileResult<CompositionPlan> trace = ProjectBankRelocationTrace(selection, compiled.Plan, layout.Plan,
                [.. banks.Select(static bank => (bank.BankId, bank.WorkspaceId))]);
            if (trace is IcFileResult<CompositionPlan>.Failure traceFailure)
            {
                return new IcFileResult<CompiledComposition>.Failure(traceFailure.Error);
            }
            CompositionPlan plan = ((IcFileResult<CompositionPlan>.Success)trace).Value;
            IcReferenceBankCompilationContext bankContext = new(identity, layout, reference.Identity, plan,
                banks, new ByteRange(0, capacity), finalization);
            IcPhysicalMapCompilationContext context = new(identity, ExperienceIds.CtrlRamReplace, physical.MapId,
                physical.Geometry, physical.Banks, physical.TopologySelection, physical.SourceEnvelope,
                bankReference: bankContext, topologyRequirement: physical.TopologyRequirement,
                nvtEndFlagResolution: physical.NvtEndFlagResolution,
                resolvedMetadataStructures: physical.ResolvedMetadataStructures, displayName: physical.DisplayName,
                metadataMap: physical.ResolvedMap!.ImageMap,
                capturedArtifacts: physical.CapturedArtifacts, resolvedMap: physical.ResolvedMap);
            V2CompiledCompositionDetails local = banks[0].LocalComposition.V2Details;
            V2CompilationProvenance provenance = new(identity, context, V2CompositionPlanCompiler.CreateBankReferencePromotion(),
                layoutProfile.EvidenceRefs, banks.SelectMany(bank => bank.LocalComposition.V2Details.Provenance.ValidationRequirements
                    .Select(validation => new CompiledBankScopedValidation(bank, validation))), []);
            CompiledInputContract inputs = new(local.InputContract.Slots.Select(slot =>
                slot.ArtifactClass == CompiledInputArtifactClass.ReferenceImage
                    ? slot.ResolveCompositeReferenceCapacity(reference.LengthBytes) : slot), local.InputContract.SpaceBindings);
            return new IcFileResult<CompiledComposition>.Success(V2CompositionPlanCompiler.MaterializeComposition(plan,
                new V2CompiledCompositionDetails(profileId, profileVersion, ExperienceIds.CtrlRamReplace,
                    CompositionKind.Replace, provenance, inputs, layout.V2Details.RegionAccessContract, local.OutputNamingRequirement,
                    local.IcNumberInputMode, ab: layout.V2Details.Ab)));
        });
    }
}
