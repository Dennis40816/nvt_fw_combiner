// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares canonical bank requests and compares both runtime-proof outcomes.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>A refusal on either side cannot equal a successful proof on the other side.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void BankProofComparisonRejectsOneSidedRefusal(bool expectedRefuses)
        {
            ArgumentException refusal = new("Synthetic refusal.");

            IcRuleRouteComparisonResult result = Comparison.CompareBankProofRefusals(
                expectedRefuses ? refusal : null, expectedRefuses ? null : refusal);

            Assert.Equal("DIFF", result.Status);
            Assert.Contains("Composition.BankRuntimeReferenceProof", result.Detail, StringComparison.Ordinal);
        }

        /// <summary>Two exceptions of the same type still differ when their messages differ.</summary>
        [Fact]
        public void BankProofComparisonRejectsDifferentRefusalMessages()
        {
            IcRuleRouteComparisonResult result = Comparison.CompareBankProofRefusals(
                new ArgumentException("First refusal."), new ArgumentException("Second refusal."));

            Assert.Equal("DIFF", result.Status);
            Assert.Contains("First refusal.", result.Detail, StringComparison.Ordinal);
            Assert.Contains("Second refusal.", result.Detail, StringComparison.Ordinal);
        }

        /// <summary>Equal messages cannot conceal a different exception type.</summary>
        [Fact]
        public void BankProofComparisonRejectsDifferentRefusalTypes()
        {
            IcRuleRouteComparisonResult result = Comparison.CompareBankProofRefusals(
                new ArgumentException("Synthetic refusal."), new InvalidOperationException("Synthetic refusal."));

            Assert.Equal("DIFF", result.Status);
            Assert.Contains(nameof(ArgumentException), result.Detail, StringComparison.Ordinal);
            Assert.Contains(nameof(InvalidOperationException), result.Detail, StringComparison.Ordinal);
        }

        /// <summary>Only exact refusal type and message equality permits composition comparison to continue.</summary>
        [Fact]
        public void BankProofComparisonAcceptsIdenticalRefusals()
        {
            IcRuleRouteComparisonResult result = Comparison.CompareBankProofRefusals(
                new ArgumentException("Synthetic refusal."), new ArgumentException("Synthetic refusal."));

            Assert.True(result.Status == "PASS", result.Detail);
        }

        /// <summary>Two successful proofs have equal outcomes.</summary>
        [Fact]
        public void BankProofComparisonAcceptsTwoSuccessfulProofs()
        {
            IcRuleRouteComparisonResult result = Comparison.CompareBankProofRefusals(null, null);

            Assert.True(result.Status == "PASS", result.Detail);
        }

        /// <summary>Equal proof refusals never bypass a semantic composition difference.</summary>
        [Fact]
        public void MatchingBankProofRefusalsStillCompareComposition()
        {
            CompiledComposition composition = Comparison.CompileComparisonBank().LocalComposition;
            CompiledComposition changed = composition.BindCapabilityFingerprint(new string('1', 64));

            IcRuleRouteComparisonResult result = AppendBankProofResult(new IcRuleRouteComparisonResult("PASS", true, "synthetic"),
                composition, changed, new ArgumentException("Synthetic refusal."), new ArgumentException("Synthetic refusal."));

            Assert.Equal("DIFF", result.Status);
            Assert.Contains("Composition.CapabilityFingerprint", result.Detail, StringComparison.Ordinal);
        }

        /// <summary>A synthetic AB reference with complete product source mappings passes the real bank proof.</summary>
        [Fact]
        public void BankProofAcceptsCompleteSyntheticSourceMappings()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51950", "2-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> _) = Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, rule, 0, false,
                out string blocker) ?? throw new InvalidDataException(blocker);
            Dictionary<string, LegacyCombinerPostbuildCommandPlan> plans = Comparison.BankPostbuildPlans(identity, request);
            LegacyCombinerPostbuildCommandPlan command = plans.Values.First();
            BankReplaceRouteBinding route = Comparison.Products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank definition.");
            (V2ExplicitMappingInputBinding[] bindings, ExplicitMapping[] mappings,
                V2RuntimeReferenceReplacePostbuildPolicy? placement) = IcRuleRouteComparisonFixture.CreateFullSourceInputs(
                identity.IcId, prepared.Banks[0].Reference.Bytes.ToArray(), command, 0,
                route.Local.Selector.Branch);
            V2RuntimeReferenceReplaceCompileRequest replace = new(bindings, mappings, postbuildPolicy: placement,
                postbuildWriteRangeSections: request.Banks[0].Processor.WriteSections, processorProtocolPlan: command.ProtocolPlan);
            TrustedProfileBundleCatalog local = BuiltInV2BundleRegistry.GetSelectedBundleEvidence(route.Local.Route.BundleId).Catalog;
            V2RuntimeReferenceBankReplacePlan full = V2CompositionPlanCompiler.PrepareAbRuntimeReferenceReplace(
                prepared.AbLayout, prepared.Reference, prepared.Definition, request.Topology.ChipCount, local,
                [.. request.Banks.Select(bank => new V2RuntimeReferenceBankReplaceRequest(bank.BankInstanceId, replace))]);
            CompiledComposition composition = Comparison.Products.AssembleBankProduct(full);

            RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(composition, plans);

            Assert.All(full.Banks, bank => AssertCompleteBankSources(bank.LocalComposition, mappings, placement?.SourceAddressSpaceId));
            Assert.Contains("bank-definition:" + full.Definition.ContentHash, proof.ValidateAndGetSemanticBindings(composition));
        }

        /// <summary>A nested bank composition reports the same semantic mutation as the top-level comparison.</summary>
        [Fact]
        public void NestedBankCompositionReportsChangedEligibility()
        {
            CompiledReferenceBank bank = Comparison.CompileComparisonBank();
            CompiledComposition changed = bank.LocalComposition.RestrictToInputInspection();
            CompiledReferenceBank changedBank = new(bank.BankId, bank.WorkspaceId, bank.OutputRange, bank.Reference, changed);

            PlanDifference nested = Assert.IsType<PlanDifference>(IcContractStructuralComparer.FirstDifference(bank, changedBank, "Bank"));
            PlanDifference top = Assert.Single(CompositionDifferences(bank.LocalComposition, changed));

            Assert.NotEqual(bank.LocalComposition.Eligibility, changed.Eligibility);
            Assert.Equal("Bank.LocalComposition.Eligibility", nested.Path);
            Assert.Equal(top with { Path = "Bank.LocalComposition." + top.Path }, nested);
        }

        /// <summary>Capability binding remains compared at both levels, including an otherwise equal IC bank.</summary>
        [Fact]
        public void NestedBankCompositionReportsChangedCapabilityFingerprint()
        {
            CompiledReferenceBank bank = Comparison.CompileComparisonBank();
            CompiledComposition changed = bank.LocalComposition.BindCapabilityFingerprint(new string('1', 64));
            CompiledReferenceBank changedBank = new(bank.BankId, bank.WorkspaceId, bank.OutputRange, bank.Reference, changed);

            PlanDifference nested = Assert.IsType<PlanDifference>(IcContractStructuralComparer.FirstDifference(bank, changedBank, "Bank"));
            PlanDifference top = Assert.Single(CompositionDifferences(bank.LocalComposition, changed));

            Assert.Equal("Bank.LocalComposition.CapabilityFingerprint", nested.Path);
            Assert.Equal(top with { Path = "Bank.LocalComposition." + top.Path }, nested);
        }

        /// <summary>A nested comparison still checks the enclosing bank placement after comparing its local composition.</summary>
        [Fact]
        public void NestedBankComparisonRetainsOutputRange()
        {
            CompiledReferenceBank bank = Comparison.CompileComparisonBank();
            CompiledReferenceBank changed = new(bank.BankId, bank.WorkspaceId,
                new ByteRange(bank.OutputRange.Start + 1, bank.OutputRange.Length), bank.Reference, bank.LocalComposition);

            PlanDifference difference = Assert.IsType<PlanDifference>(IcContractStructuralComparer.FirstDifference(bank, changed, "Bank"));

            Assert.StartsWith("Bank.OutputRange.", difference.Path, StringComparison.Ordinal);
        }

        /// <summary>Every nested IC composition must retain its real source identity.</summary>
        [Fact]
        public void NestedBankCompositionRejectsMissingIcIdentity()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest _,
                ImmutableArray<PlanDifference> _) = Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, rule, 0, false,
                out string blocker) ?? throw new InvalidDataException(blocker);
            CompiledComposition local = prepared.Banks[0].LocalComposition;

            PlanDifference difference = Assert.IsType<PlanDifference>(IcContractStructuralComparer.FirstDifference(
                new { LocalComposition = local }, new { LocalComposition = local }, "Bank"));

            Assert.Equal(new PlanDifference("Bank.LocalComposition.IcSourceIdentity", "present", "missing"), difference);
        }
    }

    private static List<PlanDifference> PublishedCompositionDifferences(CapabilityRouteIdentity identity,
        CompiledComposition expected, CompiledComposition actual)
    {
        List<PlanDifference> differences = CompositionDifferences(expected, actual);
        if (NeutralPlanComparison.StandardOverlayCapacity(identity.RouteId) is not null)
        {
            NeutralPlanComparison.AssertStandardOverlayPlan(expected.Plan, actual.Plan);
            foreach (PlanDifference approved in NeutralPlanComparison.StandardOverlayDifferences(
                expected.Plan.OutputInitialization.Capacity, actual.Plan.OrderedOperations[0].Kind == CompositionOperationKind.ExclusiveMerge))
            {
                Assert.True(differences.Remove(approved));
            }
        }
        return differences;
    }

    internal static List<PlanDifference> CompositionDifferences(CompiledComposition expected, CompiledComposition actual)
    {
        if (actual.V2Details.Provenance.IcIdentity is null)
        {
            return [new PlanDifference("IcSourceIdentity", "present", "missing")];
        }
        List<PlanDifference> differences = [.. NeutralPlanComparison.Compare(expected.Plan, actual.Plan)];
        AddGeneralCompositionDifferences(expected, actual, differences);
        AddPhysicalCompositionDifferences(expected, actual, differences);
        AddCtrlRamMapProvenanceDifferences(expected, actual, differences);
        return differences;
    }

    private CompiledReferenceBank CompileComparisonBank()
    {
        (CapabilityRouteIdentity identity, IcRuleSelection rule) = BankProofSelection("NT51919", "2-8-ic");
        (V2RuntimeReferenceBankReplacePlan _, IcBankReplaceCompileRequest request,
            ImmutableArray<PlanDifference> _) = PrepareCanonicalBankComparison(products.Catalog, identity, rule, 0, false,
            out string blocker) ?? throw new InvalidDataException(blocker);
        CompiledComposition actual = products.DynamicSource.Compilation.CompileBankReplace(identity, DynamicDeclaration(identity, rule), request).Require();
        IPhysicalCompilationContext physical = Assert.IsType<IPhysicalCompilationContext>(actual.V2Details.Provenance.Context, exactMatch: false);
        Assert.NotNull(physical.BankReference);
        return physical.BankReference.Banks[0];
    }

    // Every product-selected source block is written and nothing else is. Only the DiffDLM source may keep unselected
    // bytes, because its sections beyond the selected chip count are inactive.
    private static void AssertCompleteBankSources(CompiledComposition composition, ExplicitMapping[] selected, string? diffSourceSpaceId)
    {
        CompiledInputSpaceBinding[] sources = [.. composition.V2Details.InputContract.SpaceBindings
            .Where(static binding => binding.SlotId == "ctrlram-source")];
        Assert.Equal(selected.Select(static mapping => mapping.SourceBindingId).Distinct().Order(StringComparer.Ordinal),
            sources.Select(static source => source.AddressSpaceId).Order(StringComparer.Ordinal));
        Assert.All(sources, source =>
        {
            AddressSpace space = Assert.Single(composition.Plan.AddressSpaces, item => item.AddressSpaceId == source.AddressSpaceId);
            ByteRange[] required = [.. selected.Where(mapping => mapping.SourceBindingId == space.AddressSpaceId)
                .Select(static mapping => mapping.SourceRange)];
            ByteRange[] written = [.. composition.Plan.OrderedOperations
                .Where(operation => operation.Kind == CompositionOperationKind.ReplaceRange && operation.SourceSpaceId == space.AddressSpaceId)
                .Select(static operation => operation.SourceRange!.Value)];
            Assert.All(required, range => Assert.Empty(range.Subtract(written)));
            Assert.All(written, range => Assert.Empty(range.Subtract(required)));
            if (space.AddressSpaceId != diffSourceSpaceId)
            {
                Assert.Empty(new ByteRange(0, space.Length).Subtract(required));
            }
        });
    }

    private IcRuleRouteComparisonResult CompareBankProofRefusals(Exception? expected, Exception? actual)
    {
        CompiledComposition composition = CompileComparisonBank().LocalComposition;
        return AppendBankProofResult(new IcRuleRouteComparisonResult("PASS", true, "synthetic"), composition, composition, expected, actual);
    }

    private static IcRuleRouteComparisonResult AppendBankProofResult(IcRuleRouteComparisonResult baseline,
        CompiledComposition expected, CompiledComposition actual, Exception? expectedRefusal, Exception? actualRefusal,
        string key = "")
    {
        return expectedRefusal?.GetType() != actualRefusal?.GetType() ||
            !StringComparer.Ordinal.Equals(expectedRefusal?.Message, actualRefusal?.Message)
            ? baseline with
            {
                Status = "DIFF",
                Detail = baseline.Detail + "; Composition.BankRuntimeReferenceProof: expected=" + DescribeBankProof(expectedRefusal) +
                    ", actual=" + DescribeBankProof(actualRefusal),
            }
            : AppendDynamicResult(baseline, expected, new BuiltInFirmwareSourceResult<CompiledComposition>.Available(actual), key);
    }

    private static string DescribeBankProof(Exception? refusal)
    {
        return refusal is null ? "PASS" : refusal.GetType().FullName + ": " + refusal.Message;
    }

    private Dictionary<string, LegacyCombinerPostbuildCommandPlan> BankPostbuildPlans(
        CapabilityRouteIdentity identity, IcBankReplaceCompileRequest request)
    {
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId) ??
            throw new InvalidDataException("No exact bank postbuild contract.");
        LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles(identity.IcId)
            .First(profile => profile.ProcessorId == binding.Local.Route.Key.PostbuildProcessorId);
        LegacyCombinerPostbuildCommandPlan plan = profile.ResolvePlan(binding.Local.Selector, request.Topology.ChipCount);
        return request.Banks.ToDictionary(static bank => bank.BankInstanceId, _ => plan, StringComparer.Ordinal);
    }

    private (CapabilityRouteIdentity Identity, IcRuleSelection Rule) BankProofSelection(string ic, string variant)
    {
        BankReplaceRouteBinding binding = CanonicalDynamicRouteInventory.FindBankReplaceBinding(ic, variant) ??
            throw new InvalidDataException("No exact bank route.");
        IcCatalogSelectionDeclaration declaration = products.Catalog.PublishedRoutes
            .First(row => row.RouteId == binding.Identity.RouteId).Publication.Selections[0];
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(products.Catalog, ic, declaration.BindingId, declaration.Facts)).Value;
        return (binding.Identity, rule);
    }

    private IcRuleSelection[] BankPublicationSelections(CapabilityRouteIdentity identity)
    {
        List<IcRuleSelection> selections = [];
        IcPublishedRoute row = Assert.Single(products.Catalog.PublishedRoutes, row => row.RouteId == identity.RouteId);
        foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
        {
            IcRuleSelection seed = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            int[] counts = [checked((int)IcRuleSelector.ParseInteger(seed.Facts["ic-count"])),
                .. IcRuleSelector.BankReferenceCountCandidates(seed)];
            selections.AddRange(counts.Distinct().Select(count => Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(products.Catalog, identity.IcId, declaration.BindingId,
                    declaration.Facts.SetItem("ic-count", IcFactValue.Integer(count)))).Value));
        }
        return [.. selections];
    }

    internal (V2RuntimeReferenceBankReplacePlan Existing, IcBankReplaceCompileRequest Request,
        ImmutableArray<PlanDifference> CommandDifferences)? PrepareCanonicalBankComparison(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule, int extraLength, bool differentSources,
        out string blocker, string? mappingRegionId = null)
    {
        BankReplaceRouteBinding? route = products.FindBankDefinition(identity.RouteId);
        if (route is null)
        {
            blocker = "no exact existing bank Replace definition";
            return null;
        }
        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
        TopologySelection topology = new(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, rule, "a-bank", topology);
        FirmwareImageMap map = route.Local.Map;
        BuiltInV2Bundle localBundle = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId];
        FirmwareFamilyResolutionDefinition family = localBundle.GetFirmwareFamily(
            route.Local.Route.ProfileId, route.Local.Route.ProfileVersion);
        if (!TryBuildBankReference(route, family, rule, count, out byte[] bytes, out blocker))
        {
            return null;
        }
        int originalLength = bytes.Length;
        Array.Resize(ref bytes, checked(bytes.Length + extraLength));
        for (int index = originalLength; index < bytes.Length; index++)
        {
            bytes[index] = checked((byte)((index % 251) + 1));
        }
        IcRegion? region = local.Plan.UserMappings.SelectMany(static policy => policy.AllowedRegions)
            .Select(id => local.Layout.Regions[id]).FirstOrDefault(region =>
                region.Owner == "tp" && region.Kind == "ctrlram" && region.Access == "explicit" && region.Range.Length >= 2 &&
                (mappingRegionId is null || region.Id == mappingRegionId));
        if (region is null || !map.Regions.Any(candidate => candidate.Owner == FirmwareRegionOwner.Tp &&
            candidate.Kind == FirmwareRegionKind.CtrlRam && candidate.Range.Contains(new ByteRange(region.Range.Start, 2))))
        {
            blocker = "no common explicit bank-local TP CtrlRAM range";
            return null;
        }
        ExplicitMapping mapping = new("bank-compare", 1, ExplicitMappingOperationKind.ReplaceRange,
            "bank-source", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(region.Range.Start, 2), OverlapPolicy.Reject, 1, "Synthetic bank comparison.");
        IcStep[] integrity = [.. local.Plan.Pre.Concat(local.Plan.Steps).Concat(local.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, local.Facts, step.Mark))];
        if (integrity is not [IcStep { Run: { } run }] || catalog.Invocations[run] is not IcExternalInvocation declaration)
        {
            blocker = "no unique bank-local processor declaration";
            return null;
        }
        return PrepareBankComparison(catalog, route, rule, local, topology, bytes, mapping, declaration, differentSources);
    }
}
