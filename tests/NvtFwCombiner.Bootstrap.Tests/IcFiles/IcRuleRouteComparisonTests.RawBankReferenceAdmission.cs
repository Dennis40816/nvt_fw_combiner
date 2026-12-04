// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares original bank bindings before the IC adapter projects local source inputs.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Missing, changed and extra bindings retain the V2 bank refusal message.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void RawBankReferenceBindingsCannotBeRebuiltBeforeAdmission(int counterexample)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            V2RuntimeReferenceBankReplaceRequest[] original = BankSelectionSourceRequests(prepared, request);
            V2RuntimeReferenceBankReplaceRequest[] changed = [.. original.Select(bank => bank with
            {
                Replace = ChangeRawBankReferenceBindings(bank.Replace, counterexample),
            })];
            BuiltInAbCtrlRamRoute v2 = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();
            BuiltInAbCtrlRamRoute ic = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

            ArgumentException expected = Assert.Throws<ArgumentException>(() => v2.Compile(changed));
            BuiltInFirmwareSourceResult<CompiledComposition> actual = ic.Compile(changed);

            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            CompositionIssue[] issues = [new CompositionIssue("input.bank-reference.invalid", expected.Message, CompositionSlotIds.ReplaceBase)];
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, actual.GetIssues(), "Public.Issues"));
            CompiledComposition acceptedV2 = v2.Compile(original).Require();
            CompiledComposition acceptedIc = ic.Compile(original).Require();
            Assert.Empty(NeutralPlanComparison.Compare(acceptedV2.Plan, acceptedIc.Plan));
        }

        /// <summary>Public AB validation preserves V2's precise address and FWConfig failures.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BrokenBankReferenceRetainsCompleteV2ValidationIssues(bool firmwareConfig)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            IcBankReplaceCompileRequest broken = firmwareConfig
                ? BreakBankFirmwareConfigPointer(selection, request) : BreakBankAddress(selection, request);
            BuiltInAbCtrlRamRoute route = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();
            byte[] brokenBytes = [.. broken.Reference.Bytes];

            AbReferenceValidation expected = new V2BuiltInFirmwareSource().ValidateAbReference(prepared.AbLayout, brokenBytes);
            AbReferenceValidation actual = Comparison.Products.DynamicSource.ValidateAbReference(route.Layout, brokenBytes);

            Assert.NotEmpty(expected.Issues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Validation.Issues"));
        }
    }

    private static IcBankReplaceCompileRequest BreakBankFirmwareConfigPointer(IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        IcBank bank = Assert.Single(selection.Layout.Banks, static bank => bank.Id == "a-bank");
        IcRegion tp = selection.Layout.Regions[Assert.IsType<string>(bank.TpCodeRegion)];
        byte[] bytes = [.. request.Reference.Bytes];
        // The shared native-input admission reads the FWConfig pointer at this TP-relative field.
        bytes.AsSpan(checked((int)(tp.Range.Start + 0x38)), sizeof(uint)).Clear();
        return request with { Reference = new FirmwareArtifactPayload(request.Reference.ArtifactId, bytes) };
    }

    private static V2RuntimeReferenceReplaceCompileRequest ChangeRawBankReferenceBindings(
        V2RuntimeReferenceReplaceCompileRequest request, int counterexample)
    {
        V2ExplicitMappingInputBinding[] bindings = counterexample switch
        {
            0 => [.. request.Bindings.Where(static binding => binding.SlotId != CompositionAddressSpaceIds.ReferenceBase)],
            1 => [.. request.Bindings.Select(static binding => binding.SlotId == CompositionAddressSpaceIds.ReferenceBase
                ? new V2ExplicitMappingInputBinding("wrong-reference", binding.SlotId, binding.ExactLengthBytes) : binding)],
            2 => [.. request.Bindings.Select(static binding => binding.SlotId == CompositionAddressSpaceIds.ReferenceBase
                ? new V2ExplicitMappingInputBinding(binding.BindingId, binding.SlotId, binding.ExactLengthBytes - 1) : binding)],
            3 => [.. request.Bindings, new V2ExplicitMappingInputBinding("unknown", "unknown", 3)],
            4 => [.. request.Bindings, request.Bindings.First(static binding => binding.SlotId == "ctrlram-source")],
            _ => throw new ArgumentOutOfRangeException(nameof(counterexample)),
        };
        return new V2RuntimeReferenceReplaceCompileRequest(bindings, request.Mappings, request.FirmwareVersionEdit,
            request.PostbuildPolicy, request.PostbuildWriteRangeSections, request.ProcessorProtocolPlan, request.SourceEnvelope);
    }
}
