// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Capabilities;

internal static partial class IcCompilationContractTestFixture
{
    internal static CompiledComposition Bank(string? changedFact = null)
    {
        CompiledComposition source = Static(ExperienceIds.AbMerge).Composition;
        FirmwareMapGeometry geometry = new("flash", 8,
        [
            new FirmwareRegion("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(0, 8), FirmwareWriteConstraint.ExplicitRange),
            new FirmwareRegion("a-bank", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange),
            new FirmwareRegion("b-bank", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(4, 4), FirmwareWriteConstraint.ExplicitRange),
        ]);
        IcPhysicalBankContext[] instances =
        [new("a-bank", "a-bank", new ByteRange(0, 4)), new("b-bank", "b-bank", new ByteRange(4, 4))];
        IcPhysicalMapCompilationContext layoutContext = new(Identity("ab-layout"), ExperienceIds.AbMerge,
            "map", geometry, instances, topologyRequirement: TopologyRequirement.NoTopologyConstraint());
        CompiledComposition layout = Recontextualize(source, layoutContext);
        CompiledComposition local = Runtime();
        if (changedFact == "local-conditional")
        {
            IcPhysicalMapCompilationContext original = (IcPhysicalMapCompilationContext)local.V2Details.Provenance.Context;
            local = Recontextualize(local, new IcPhysicalMapCompilationContext(original.IcIdentity!, original.ModeId,
                original.MapId, original.Geometry, original.Banks, processorWriteViewIds: original.ProcessorWriteViewIds,
                topologyRequirement: original.TopologyRequirement));
        }
        string bankId = changedFact == "b-bank" ? "b-bank" : "a-bank";
        long outputStart = changedFact == "b-bank" ? 4 : 0;
        string workspaceId = changedFact == "workspace" ? "other-work" : bankId + "-work";
        byte[] referenceBytes = new byte[8];
        referenceBytes[0] = (byte)(changedFact == "reference" ? 1 : 0);
        FirmwareArtifactIdentity reference = new FirmwareArtifactPayload("reference-base", referenceBytes).Identity;
        CompiledReferenceBank bank = new(bankId, workspaceId, new ByteRange(outputStart, 4),
            new FirmwareArtifactPayload("ab-replace/" + bankId + "/reference", referenceBytes.AsSpan(checked((int)outputStart), 4)).Identity, local);
        CompositionOperation mapping = local.Plan.OrderedOperations[0];
        CompositionOperation processor = local.Plan.OrderedOperations[1];
        CompositionPlan plan = new(
            [ImageInitialization.Reference("output-image", "reference-base", 8), ImageInitialization.Blank(workspaceId, 4, 0)],
            "output-image",
            [new AddressSpace("reference-base", 8, AddressSpaceMutability.Immutable),
                new AddressSpace(bank.Reference.ArtifactId, 4, AddressSpaceMutability.Immutable),
                local.Plan.AddressSpaces.Single(static space => space.AddressSpaceId == "source-a"),
                new AddressSpace("output-image", 8, AddressSpaceMutability.Mutable),
                new AddressSpace(workspaceId, 4, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange(bankId + "/seed", 10, bank.Reference.ArtifactId, new ByteRange(0, 4),
                workspaceId, new ByteRange(0, 4), OverlapPolicy.ReplaceExisting, "Seed immutable reference."),
                CompositionOperation.ReplaceRange(bankId + "/" + mapping.OperationId, 20, "source-a", mapping.SourceRange!.Value,
                    workspaceId, mapping.TargetRange, OverlapPolicy.ReplaceExisting, "Apply checked local mapping."),
                CompositionOperation.RunExternalProcessor(bankId + "/" + processor.OperationId, 30,
                    workspaceId, processor.TargetRange, processor.ExternalProcessorInvocation!,
                    OverlapPolicy.ReplaceExisting, "Apply checked local processor."),
                CompositionOperation.CopyRange(bankId + "/publish", 40, workspaceId, new ByteRange(0, 4),
                    "output-image", changedFact == "placement" ? new ByteRange(4, 4) : new ByteRange(outputStart, 4),
                    OverlapPolicy.ReplaceExisting, "Publish checked local bank.")]);
        IcCompilationIdentity identity = Identity("ab-layout");
        IcReferenceBankCompilationContext obligations = new(identity, layout, reference, plan, [bank],
            new ByteRange(0, 4), BankReferenceFinalizationKind.RestoreAddresses);
        IcPhysicalMapCompilationContext context = new(identity, ExperienceIds.CtrlRamReplace, "map", geometry,
            instances, bankReference: obligations, topologyRequirement: TopologyRequirement.NoTopologyConstraint());
        CompiledProfilePromotion promotion = new(CompiledProfilePromotionStage.ExecutableCandidate,
            [new CompiledProfilePromotionBlocker("golden", CompiledProfilePromotionBlockerKind.Golden,
                "Synthetic candidate has no certified Golden output.", []),
             new CompiledProfilePromotionBlocker("review", CompiledProfilePromotionBlockerKind.HumanReview,
                "Synthetic candidate requires owner review.", [])]);
        V2CompilationProvenance provenance = new(identity, context, promotion, ["synthetic-evidence"], [], []);
        CompiledInputContract inputs = new(
            [CompiledInputSlotTestFactory.Create("reference-base", "reference", CompiledInputArtifactClass.ReferenceImage,
                true, CompiledInputSlotCardinality.ExactlyOne, [".bin"],
                new CompiledExactResolvedMapCapacityInputLengthRequirement(8), new CompiledNoInputNormalization()),
             local.V2Details.InputContract.Slots.Single(static slot => slot.SlotId == "source-slot")],
            [new CompiledInputSpaceBinding("reference-base", "reference-base", CompiledInputInstancePolicy.Singleton),
             local.V2Details.InputContract.SpaceBindings.Single(static binding => binding.AddressSpaceId == "source-a")]);
        V2CompiledCompositionDetails details = new("synthetic-bank-profile", "1.0.0", ExperienceIds.CtrlRamReplace,
            CompositionKind.Replace, provenance, inputs, source.V2Details.RegionAccessContract,
            source.V2Details.OutputNamingRequirement, IcNumberInputMode.SingleSelector);
        return CompiledComposition.CreateV2(plan, details);
    }
}
