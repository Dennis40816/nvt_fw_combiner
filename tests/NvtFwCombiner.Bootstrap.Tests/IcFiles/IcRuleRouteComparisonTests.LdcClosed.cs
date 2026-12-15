// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks closed publication through the actual IC source and compiler owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>No-LDC publication retains DP/TP admission and exactly the approved overlay plan differences.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0x80000)]
        [InlineData(LdcStandard1024Layout, 0x100000)]
        public void ClosedLdcStandardPublicationAcceptsTheOriginalInputs(string layout, int length)
        {
            ArgumentNullException.ThrowIfNull(layout);
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            CanonicalCompiledRoute published = compiler.CompileMapBoundPublication(identity, length, [],
                ["dp-input", "tp-input"], layout, null, declarationOnly: true).Require();
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, false);
            CompiledComposition original = Comparison.CompileSelectedStandard(identity, rule);
            CompiledInputContract contract = published.Composition.V2Details.InputContract;

            Assert.Equal(["dp-input", "tp-input"], contract.Slots.Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(contract.SpaceBindings, static binding => binding.SlotId == "ldc-input");
            CompiledInputSelectionGroup group = Assert.Single(contract.SelectionGroups);
            Assert.Equal("ldc-selection", group.GroupId);
            Assert.Equal(0, group.MinimumSelected);
            Assert.Empty(group.SelectedSlotIds);
            NeutralPlanComparison.AssertStandardOverlayPlan(original.Plan, published.Composition.Plan);
            CompositionOperation first = published.Composition.Plan.OrderedOperations[0];
            CompositionOperation missingTp = first.Kind == CompositionOperationKind.ExclusiveMerge
                ? CompositionOperation.ExclusiveMerge(first.OperationId, first.Sequence, first.TargetSpaceId,
                    [first.ExclusiveMergeSlots[0]], first.OverlapPolicy, first.Reason)
                : first;
            CompositionPlan unproved = new(published.Composition.Plan.Initializations, published.Composition.Plan.OutputSpaceId,
                published.Composition.Plan.AddressSpaces, [missingTp]);
            _ = Assert.ThrowsAny<XunitException>(() => NeutralPlanComparison.AssertStandardOverlayPlan(original.Plan, unproved));
            Assert.Empty(CompareNeutralExecution(TransportPlan(original.Plan), TransportPlan(published.Composition.Plan)));
            Assert.DoesNotContain(request.Inputs, static input => input.SlotId == "ldc-input");
        }

        /// <summary>The closed 1024k AB Merge publication neither offers nor requires an LDC input.</summary>
        [Fact]
        public void ClosedLdcAbMergePublicationKeepsOnlyTheDpAbAndTpInputs()
        {
            const string layout = "nt51951-ab-merge-1024k";
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            CompiledInputContract contract = compiler.CompileMapBoundPublication(identity, 0x100000, [],
                ["dp-ab-input", "tp-a-input", "tp-b-input"], layout, null, declarationOnly: true).Require()
                .Composition.V2Details.InputContract;

            Assert.Equal(["dp-ab-input", "tp-a-input", "tp-b-input"],
                contract.Slots.Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(contract.SpaceBindings, static binding => binding.SlotId == "ldc-input");
            Assert.All(contract.SelectionGroups, static group => Assert.DoesNotContain("ldc-input", group.SelectedSlotIds));
            Assert.All(contract.SelectionGroups.Where(static group => group.GroupId == "ldc-selection"),
                static group => Assert.Equal(0, group.MinimumSelected));
        }

        /// <summary>The bank layout's second group is optional and never becomes a replacement input.</summary>
        [Theory]
        [InlineData("1-ic")]
        [InlineData("2-ic")]
        public void ClosedLdcBankPublicationAcceptsTheOriginalInputs(string count)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51951", count);
            (V2RuntimeReferenceBankReplacePlan existing, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> _) = Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, rule, 0, false,
                    out string blocker) ?? throw new InvalidDataException(blocker);

            CompiledComposition published = Comparison.Products.DynamicSource.Compilation.CompileBankReplace(identity,
                Comparison.DynamicDeclaration(identity, rule), request).Require();
            CompiledComposition original = Comparison.Products.AssembleBankProduct(existing);
            IPhysicalCompilationContext physical = Assert.IsType<IPhysicalCompilationContext>(
                published.V2Details.Provenance.Context, exactMatch: false);
            CompiledInputContract layoutInputs = physical.BankReference!.LayoutComposition.V2Details.InputContract;

            Assert.Equal(["dp-selection", "ldc-selection"], layoutInputs.SelectionGroups.Select(static group => group.GroupId));
            CompiledInputSelectionGroup ldc = layoutInputs.SelectionGroups[1];
            Assert.Equal(0, ldc.MinimumSelected);
            Assert.Empty(ldc.SelectedSlotIds);
            Assert.DoesNotContain(layoutInputs.Slots, static slot => slot.SlotId == "ldc-input");
            Assert.Empty(published.V2Details.InputContract.SelectionGroups);
            Assert.Null(IcContractStructuralComparer.FirstDifference(original.V2Details.InputContract,
                published.V2Details.InputContract, "InputContract"));
            Assert.DoesNotContain(published.V2Details.InputContract.Slots, static slot => slot.SlotId == "ldc-input");
            Assert.DoesNotContain(request.BaseRequest.Inputs, static input => input.SlotId == "ldc-input");
            Assert.Empty(NeutralPlanComparison.Compare(original.Plan, published.Plan));
            Assert.Empty(CompareNeutralExecution(TransportPlan(original.Plan), TransportPlan(published.Plan),
                existing.CreateExecutionInput(BankComparisonSources(existing))));
        }

        /// <summary>An approved layout group count cannot hide another field change in the existing group.</summary>
        [Theory]
        [InlineData("1-ic")]
        [InlineData("2-ic")]
        public void LdcBankCountAllowanceDoesNotHideAnotherLayoutContractDifference(string count)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51951", count);
            (V2RuntimeReferenceBankReplacePlan existing, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> _) = Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, rule, 0, false,
                    out string blocker) ?? throw new InvalidDataException(blocker);
            CompiledComposition published = Comparison.Products.DynamicSource.Compilation.CompileBankReplace(identity,
                Comparison.DynamicDeclaration(identity, rule), request).Require();
            IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(
                published.V2Details.Provenance.Context, exactMatch: false);
            CompiledComposition layout = context.BankReference!.LayoutComposition;
            V2CompiledCompositionDetails details = layout.V2Details;
            CompiledInputSelectionGroup dp = details.InputContract.SelectionGroups[0];
            CompiledInputSelectionGroup changedDp = new(new InputSelectionGroupDefinition(dp.GroupId, dp.MemberSlotIds, 0, 1),
                dp.ApplicableMemberSlotIds, [], 0, dp.NotApplicableReasons);
            CompiledInputContract changedInputs = new(details.InputContract.Slots, details.InputContract.SpaceBindings,
                [changedDp, details.InputContract.SelectionGroups[1]]);
            CompiledComposition changed = CompiledComposition.CreateV2(layout.Plan, new V2CompiledCompositionDetails(
                details.ProfileId, details.ProfileVersion, details.ExperienceId, details.CompositionKind, details.Provenance,
                changedInputs, details.RegionAccessContract, details.OutputNamingRequirement, details.IcNumberInputMode,
                details.AdditionalDeliveries, details.Ab));
            List<PlanDifference> differences = [];

            AddGeneralCompositionDifferences(existing.AbLayout, changed, differences);

            Assert.Contains(differences, static difference => difference.Path == "InputContract.SelectionGroups.Count" &&
                difference.Expected == "1" && difference.Actual == "2");
            Assert.Contains(differences, static difference => difference.Path == "InputContract.SelectionGroups[0].MaximumSelected" &&
                difference.Expected == "1" && difference.Actual == "0");
            Assert.False(MatchesExpectedDifferences(identity.RouteId,
                [.. differences.Select(static difference => difference with { Path = "Physical.BankReference.LayoutComposition." + difference.Path })]));
        }
    }
}
