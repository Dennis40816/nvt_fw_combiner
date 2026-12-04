// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Restores successful caller alignment-one parity with explicit map topology.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>An aligned mapping with caller alignment one retains the complete admitted V2 plan and execution.</summary>
        [Fact]
        public async Task RegionAlignmentOneWithDeclaredTopologyMatchesV2()
        {
            (V2RuntimeReferenceBankReplacePlan prepared, IcRuleSelection rule, IcRuleCompileRequest request) =
                Comparison.ProfileContractAlignmentRequest(0, 4, 1);
            BankReplaceRouteBinding route = CanonicalDynamicRouteInventory.FindBankReplaceBinding("NT51929", "1-ic")
                ?? throw new InvalidDataException("No bank route.");
            TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
            FirmwareArtifactPayload reference = new("reference-base", prepared.Banks[0].Reference.Bytes);
            IcResolvedProcessor processor = Assert.Single(request.Processors.Values);
            V2RuntimeReferenceReplaceCompileRequest replace = new(request.Inputs.Select(static input =>
                new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)), request.Mappings,
                postbuildPolicy: processor.Placement, postbuildWriteRangeSections: processor.WriteSections,
                processorProtocolPlan: processor.Protocol);

            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId].CompileRuntimeReferenceReplace(
                route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, "NT51929",
                ExperienceIds.CtrlRamReplace, topology, [reference], replace);
            Comparison.CapturedOutput.WriteLine("V2 alignment-one compilation: " + CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            Assert.True(expected.IsCompiled, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            CompiledComposition baseline = Assert.IsType<CompiledComposition>(expected.CompiledComposition);
            IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Value;

            ExplicitMapping mapping = Assert.Single(request.Mappings);
            Assert.Equal(1, mapping.Alignment);
            Assert.Equal(4, rule.Layout.Regions["normal-ctrlram"].Alignment);
            Assert.Equal(0, mapping.TargetRange.Start % 4);
            Assert.Equal(4, mapping.TargetRange.Length);
            Assert.Equal(route.Local.Map.MapId, baseline.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(topology,
                baseline.V2Details.Provenance.ResolvedMap.TopologySelection, "Alignment.Topology"));
            Assert.Empty(expected.Issues);
            Assert.Empty(V2RegionAlignmentIssues(rule, request));
            Assert.Empty(NeutralPlanComparison.Compare(baseline.Plan, actual.Plan));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));
            Assert.Empty(NeutralPlanComparison.CompareValidations(baseline.V2Details.Provenance.ValidationRequirements, actual.Validations));

            Dictionary<string, byte[]> inputs = BankComparisonSources(prepared);
            inputs.Add(reference.ArtifactId, reference.Bytes.ToArray());
            byte[] replacement = [0x11, 0x22, 0x33, 0x44];
            replacement.CopyTo(inputs[mapping.SourceBindingId], checked((int)mapping.SourceRange.Start));
            CompositionExecutionInput input = new(inputs);
            CompositionExecutionResult left = await IcRuleGoldenExecutionTests.ExecutePlanAsync(baseline.Plan, input, topology.ChipCount,
                $"alignment-one-v2-{Guid.NewGuid():N}");
            CompositionExecutionResult right = await IcRuleGoldenExecutionTests.ExecutePlanAsync(actual.Plan, input, topology.ChipCount,
                $"alignment-one-ic-{Guid.NewGuid():N}");

            Assert.True(left.Status == CompositionExecutionStatus.Succeeded, CompositionExecutionTestSupport.FormatIssues(left.Issues));
            Assert.True(right.Status == CompositionExecutionStatus.Succeeded, CompositionExecutionTestSupport.FormatIssues(right.Issues));
            Assert.Empty(left.Issues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(left.Issues, right.Issues, "Alignment.Execution.Issues"));
            Assert.Equal(left.OutputBytes.ToArray(), right.OutputBytes.ToArray());
            Assert.NotEmpty(left.Mutations);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(left.Mutations, right.Mutations, "Alignment.Execution.Mutations"));
        }
    }
}
