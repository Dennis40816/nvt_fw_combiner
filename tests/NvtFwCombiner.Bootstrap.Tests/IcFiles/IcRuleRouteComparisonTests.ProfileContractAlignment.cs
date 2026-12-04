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

/// <summary>Compares caller and physical alignment through the existing V2 admission and execution owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Misaligned ranges and caller-owned alignment preserve the complete V2 issue list for the same physical geometry.</summary>
    [Theory]
    [InlineData(1, 4, 1)]
    [InlineData(0, 3, 1)]
    [InlineData(0, 4, 4)]
    public void RegionAlignmentRefusalRetainsCompleteV2Issues(int offset, int length, int alignment)
    {
        (V2RuntimeReferenceBankReplacePlan _, IcRuleSelection rule, IcRuleCompileRequest request) =
            ProfileContractAlignmentRequest(offset, length, alignment);
        IReadOnlyList<CompositionIssue> expected = V2RegionAlignmentIssues(rule, request);

        IcFileError actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(products.Catalog, rule, request)).Error;

        Assert.Equal(IcFileErrorCode.InvalidCompilation, actual.Code);
        Assert.Equal(expected[0].Code, actual.Subject);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual.CompilationIssues, "Alignment.Issues"));
    }

    /// <summary>An aligned range with caller alignment one retains the actual V2 plan and complete processor output.</summary>
    [Fact]
    public async Task RegionAlignmentOneRetainsV2PlanAndBytesAsync()
    {
        (V2RuntimeReferenceBankReplacePlan prepared, IcRuleSelection rule, IcRuleCompileRequest request) =
            ProfileContractAlignmentRequest(0, 4, 1);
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
        output.WriteLine("V2 full compilation: " + CompositionExecutionTestSupport.FormatIssues(expected.Issues));
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(products.Catalog, rule, request);
        output.WriteLine("IC full compilation: " + (candidate is IcFileResult<IcCompiledRulePlan>.Failure refused
            ? CompositionExecutionTestSupport.FormatIssues(refused.Error.CompilationIssues) : "compiled"));
        Assert.Equal(expected.IsCompiled, candidate is IcFileResult<IcCompiledRulePlan>.Success);
        CompositionPlan expectedPlan = Assert.IsType<CompiledComposition>(expected.CompiledComposition).Plan;

        IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            candidate).Value;

        Assert.Empty(expected.Issues);
        Assert.Empty(NeutralPlanComparison.Compare(expectedPlan, actual.Plan));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(expectedPlan), CompiledComposition.FingerprintRulePlan(actual.Plan));
        Dictionary<string, byte[]> inputs = bindings.Where(static binding => binding.SlotId == "ctrlram-source")
            .ToDictionary(static binding => binding.BindingId, static binding => new byte[checked((int)binding.ExactLengthBytes)], StringComparer.Ordinal);
        inputs.Add(reference.ArtifactId, reference.Bytes.ToArray());
        CompositionExecutionInput input = new(inputs);
        CompositionExecutionResult left = await IcRuleGoldenExecutionTests.ExecutePlanAsync(expectedPlan, input, 1, $"alignment-v2-{Guid.NewGuid():N}");
        CompositionExecutionResult right = await IcRuleGoldenExecutionTests.ExecutePlanAsync(actual.Plan, input, 1, $"alignment-ic-{Guid.NewGuid():N}");
        Assert.True(left.Status == CompositionExecutionStatus.Succeeded, CompositionExecutionTestSupport.FormatIssues(left.Issues));
        Assert.True(right.Status == CompositionExecutionStatus.Succeeded, CompositionExecutionTestSupport.FormatIssues(right.Issues));
        Assert.Empty(left.Issues);
        Assert.Empty(right.Issues);
        Assert.Equal(left.OutputBytes.ToArray(), right.OutputBytes.ToArray());
        Assert.Empty(IcContractStructuralComparer.AllDifferences(left.Mutations, right.Mutations, "Alignment.Mutations"));
    }

    private static IReadOnlyList<CompositionIssue> V2RegionAlignmentIssues(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        V2RuntimeReferenceReplaceCompileRequest replace = new(request.Inputs.Select(static input =>
            new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)), request.Mappings);
        List<CompositionIssue> issues = [];
        Dictionary<string, V2ExplicitMappingInputBinding> bindings = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceBindings(
            rule.Plan.Initial.Input!, rule.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage, replace, issues);
        V2CompositionPlanCompiler.LoweredRegionAccess access = IcContractProjector.ProjectReferenceAdmissionAccess(rule);
        IcStep integrity = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        _ = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceMappings(rule.Plan.UserMappings[0].Input,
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
