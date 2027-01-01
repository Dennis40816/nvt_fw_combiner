// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Capabilities;

internal static partial class IcCompilationContractTestFixture
{
    internal static CompiledComposition Bank(string? changedFact = null, CompiledComposition? local = null)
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
        local ??= Runtime();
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
        CompositionPlan plan = BankPlan(reference, [bank], changedFact == "placement" ? new ByteRange(4, 4) : null);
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

    internal static CompositionPlan BankPlan(FirmwareArtifactIdentity reference,
        IReadOnlyList<CompiledReferenceBank> banks, ByteRange? publishRangeOverride = null)
    {
        List<CompositionOperation> operations = [.. banks.Select((bank, index) =>
            CompositionOperation.CopyRange(bank.BankId + "/seed", (index + 1) * 10,
                bank.Reference.ArtifactId, new ByteRange(0, bank.OutputRange.Length),
                bank.WorkspaceId, new ByteRange(0, bank.OutputRange.Length),
                OverlapPolicy.ReplaceExisting, "Seed immutable reference."))];
        foreach (CompiledReferenceBank bank in banks)
        {
            CompositionOperation mapping = bank.LocalComposition.Plan.OrderedOperations[0];
            CompositionOperation processor = bank.LocalComposition.Plan.OrderedOperations[1];
            ByteRange wholeLocal = new(0, bank.OutputRange.Length);
            int sequence = operations.Count * 10;
            operations.Add(CompositionOperation.ReplaceRange(bank.BankId + "/" + mapping.OperationId, sequence + 10,
                mapping.SourceSpaceId!, mapping.SourceRange!.Value, bank.WorkspaceId, mapping.TargetRange,
                OverlapPolicy.ReplaceExisting, "Apply checked local mapping."));
            operations.Add(CompositionOperation.RunExternalProcessor(bank.BankId + "/" + processor.OperationId, sequence + 20,
                bank.WorkspaceId, processor.TargetRange, processor.ExternalProcessorInvocation!,
                OverlapPolicy.ReplaceExisting, "Apply checked local processor."));
            operations.Add(CompositionOperation.CopyRange(bank.BankId + "/publish", sequence + 30,
                bank.WorkspaceId, wholeLocal, "output-image", publishRangeOverride ?? bank.OutputRange,
                OverlapPolicy.ReplaceExisting, "Publish checked local bank."));
        }
        return new CompositionPlan(
            [ImageInitialization.Reference("output-image", reference.ArtifactId, reference.LengthBytes),
                .. banks.Select(static bank => ImageInitialization.Blank(bank.WorkspaceId, bank.OutputRange.Length, 0))],
            "output-image",
            [new AddressSpace(reference.ArtifactId, reference.LengthBytes, AddressSpaceMutability.Immutable),
                .. banks.Select(static bank => new AddressSpace(bank.Reference.ArtifactId, bank.Reference.LengthBytes, AddressSpaceMutability.Immutable)),
                banks[0].LocalComposition.Plan.AddressSpaces.Single(static space => space.AddressSpaceId == "source-a"),
                new AddressSpace("output-image", reference.LengthBytes, AddressSpaceMutability.Mutable),
                .. banks.Select(static bank => new AddressSpace(bank.WorkspaceId, bank.OutputRange.Length, AddressSpaceMutability.Mutable))],
            operations);
    }
}
