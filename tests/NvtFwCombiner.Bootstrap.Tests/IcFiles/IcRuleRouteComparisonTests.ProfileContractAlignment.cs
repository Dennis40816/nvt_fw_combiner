// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares caller and physical alignment through the existing V2 admission and execution owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Misaligned ranges and caller-owned alignment preserve the complete V2 issue list for the same physical geometry.</summary>
        [Theory]
        [InlineData(1, 4, 1)]
        [InlineData(0, 3, 1)]
        [InlineData(0, 4, 4)]
        public void RegionAlignmentRefusalRetainsCompleteV2Issues(int offset, int length, int alignment)
        {
            (V2RuntimeReferenceBankReplacePlan _, IcRuleSelection rule, IcRuleCompileRequest request) =
                Comparison.ProfileContractAlignmentRequest(offset, length, alignment);
            IReadOnlyList<CompositionIssue> expected = V2RegionAlignmentIssues(rule, request);

            IcFileError actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidCompilation, actual.Code);
            Assert.Equal(expected[0].Code, actual.Subject);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual.CompilationIssues, "Alignment.Issues"));
        }

        /// <summary>An aligned mapping cannot bypass the complete V2 preparation refusal when topology is absent.</summary>
        [Fact]
        public void RegionAlignmentOneRetainsV2PreparationRefusal()
        {
            (V2RuntimeReferenceBankReplacePlan prepared, IcRuleSelection rule, IcRuleCompileRequest request) =
                Comparison.ProfileContractAlignmentRequest(0, 4, 1);
            BankReplaceRouteBinding route = CanonicalDynamicRouteInventory.FindBankReplaceBinding("NT51929", "1-ic")
                ?? throw new InvalidDataException("No bank route.");
            LegacyCombinerPostbuildCommandPlan command = BuiltInPostbuildProfileCatalog.GetProfiles("NT51929")
                .First(profile => profile.ProcessorId == route.Local.Route.Key.PostbuildProcessorId).ResolvePlan(route.Local.Selector, 1);
            FirmwareArtifactPayload reference = new("reference-base", prepared.Banks[0].Reference.Bytes);
            (V2ExplicitMappingInputBinding[] bindings, ExplicitMapping[] mappings, V2RuntimeReferenceReplacePostbuildPolicy? placement) =
                IcRuleRouteComparisonFixture.CreateFullSourceInputs("NT51929", reference.Bytes.ToArray(), command, 0, route.Local.Selector.Branch);
            request = request with
            {
                Inputs = [.. bindings.Select(static binding => new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))],
                Mappings = [.. mappings],
            };
            Assert.Empty(V2RegionAlignmentIssues(rule, request));
            IcResolvedProcessor processor = Assert.Single(request.Processors.Values);
            V2RuntimeReferenceReplaceCompileRequest replace = new(request.Inputs.Select(static input =>
                new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)), request.Mappings,
                postbuildPolicy: placement, postbuildWriteRangeSections: processor.WriteSections,
                processorProtocolPlan: processor.Protocol);
            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[prepared.Definition.Local.Bundle.BundleId].CompileRuntimeReferenceReplace(
                prepared.Definition.Local.ProfileId, prepared.Definition.Local.ProfileVersion, prepared.Definition.Local.MemberId,
                ExperienceIds.CtrlRamReplace, prepared.AbLayout.V2Details.Provenance.ResolvedMap.TopologySelection, [reference], replace);
            Comparison.CapturedOutput.WriteLine("V2 full compilation: " + CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request);
            Comparison.CapturedOutput.WriteLine("IC low-level plan construction (not public admission): " + (candidate is IcFileResult<IcCompiledRulePlan>.Failure refused
                ? CompositionExecutionTestSupport.FormatIssues(refused.Error.CompilationIssues) : "compiled"));
            Assert.Null(prepared.AbLayout.V2Details.Provenance.ResolvedMap.TopologySelection);
            Assert.False(expected.IsCompiled);
            Assert.Null(expected.CompiledComposition);
            Assert.Equal("profile.v2.compile.preparation-not-admitted", Assert.Single(expected.Issues).Code);
            CapabilityRouteIdentity identity = Assert.Single(Comparison.Products.Policy.Routes, item =>
                item.Identity.IcId == "NT51929" && item.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                item.Identity.IcCountVariant == "1-ic" && item.Identity.MapVariant == route.Local.Map.MapId).Identity;
            (IcPublishedRoute publication, IcRuleSelection _, IcRuleCompileRequest _) = Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            BuiltInFirmwareSourceResult<CompiledComposition> actual = Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(
                identity, publication.Publication.Selections[0], [reference], replace,
                prepared.AbLayout.V2Details.Provenance.ResolvedMap.TopologySelection);
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, refusal.CompilationIssues, "Preparation.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
        }
    }

    private static IReadOnlyList<CompositionIssue> V2RegionAlignmentIssues(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        V2RuntimeReferenceReplaceCompileRequest replace = new(request.Inputs.Select(static input =>
            new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)), request.Mappings);
        List<CompositionIssue> issues = [];
        Dictionary<string, V2ExplicitMappingInputBinding> bindings = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceBindings(
            rule.Plan.Initial.Input!, rule.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage, replace, issues);
        LoweredRegionAccess access = IcContractProjector.ProjectReferenceAdmissionAccess(rule);
        IcStep integrity = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        _ = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceMappings(rule.Plan.UserMappings[0].Input,
            CompositionAddressSpaceIds.OutputImage, true, integrity.Id ?? integrity.Run, integrity.Sequence ?? int.MaxValue,
            rule.Layout.Size.Length!.Value, [.. access.RegionsById.Values], replace, bindings, access, issues);
        return issues.Count == 0 ? [] : V2CompositionPlanCompileResult.Failed(issues).Issues;
    }

    private (V2RuntimeReferenceBankReplacePlan Prepared, IcRuleSelection Rule, IcRuleCompileRequest Request) ProfileContractAlignmentRequest(
        int offset, int length, int alignment)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection outer) = BankProofSelection("NT51929", "1-ic");
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest seed, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, outer, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        IcRuleSelection rule = IcRuleCompiler.SelectBankLocal(products.Catalog, outer, "a-bank", seed.Topology);
        IcBankReplaceRequest bank = seed.Banks[0];
        ExplicitMapping original = bank.Mappings[0];
        IcRegion target = rule.Layout.Regions["normal-ctrlram"];
        rule = rule with
        {
            Layout = rule.Layout with
            {
                Regions = rule.Layout.Regions.SetItem(target.Id, target with { Alignment = 4 }),
                PhysicalRegions = [.. rule.Layout.Regions.Values.Where(static region => region.Origin == "map")
                    .Select(region => region.Id == target.Id ? region with { Alignment = 4 } : region)],
            },
        };
        ExplicitMapping mapping = new(original.MappingId, original.Sequence, original.OperationKind,
            original.SourceBindingId, new ByteRange(original.SourceRange.Start, length), original.TargetSpaceId,
            new ByteRange(target.Range.Start + offset, length), original.OverlapPolicy, alignment, original.Reason);
        IcRuleCompileRequest request = IcRuleCompiler.CreateBankLocalRequest(outer, rule, seed,
            bank with { Mappings = [mapping] }, prepared.Banks[0].Reference.LengthBytes);
        return (prepared, rule, request);
    }
}
