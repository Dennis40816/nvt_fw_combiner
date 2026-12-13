// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Locks caller mapping order and admission precedence against V2.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Caller sequences order reversed mappings between version patches and the processor.</summary>
        [Fact]
        public void FirmwareVersionMappingsKeepCallerSequence()
        {
            (V2CompositionPlanCompileResult expected, IcFileResult<IcCompiledRulePlan> actual) = Comparison.CompareVersionOrder(200, VersionEdit(0x1F200));

            Assert.True(expected.IsCompiled, string.Join("; ", expected.Issues.Select(static issue => issue.Message)));
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(actual).Value;
            Assert.Empty(NeutralPlanComparison.Compare(Assert.IsType<CompiledComposition>(expected.CompiledComposition).Plan, compiled.Plan));
            Assert.Equal<string>(["patch-fw-version-and-bar", "patch-fw-sub-version", "version-map-1", "version-map-0"],
                compiled.Plan.OrderedOperations.Take(4).Select(static operation => operation.OperationId));
            Assert.Equal<int>([10, 20, 100, 200, int.MaxValue], compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
        }

        /// <summary>A mapping at processor sequence wins over an invalid version edit, as in V2.</summary>
        [Fact]
        public void FirmwareVersionDoubleErrorKeepsV2Precedence()
        {
            (V2CompositionPlanCompileResult expected, IcFileResult<IcCompiledRulePlan> actual) = Comparison.CompareVersionOrder(int.MaxValue, VersionEdit(0));

            CompositionIssue issue = new("profile.v2.runtime-reference-replace.processor-order-invalid",
                "Every runtime reference Replace mapping must run before the profile-owned Legacy Combiner refresh stage.", "postbuild-single");
            Assert.False(expected.IsCompiled);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issue, Assert.Single(expected.Issues), "V2.Issue"));
            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error;
            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Equal(issue.Code, error.Subject);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issue, Assert.Single(error.CompilationIssues), "Compiler.Issue"));
        }
    }

    private (V2CompositionPlanCompileResult Expected, IcFileResult<IcCompiledRulePlan> Actual) CompareVersionOrder(
        int sequence, V2RuntimeReferenceReplaceFirmwareVersionEdit? edit)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection outer) = BankProofSelection("NT51929", "1-ic");
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest bank, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, outer, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        BankReplaceRouteBinding route = products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");
        IcRuleSelection rule = IcRuleCompiler.SelectBankLocal(products.Catalog, outer, "a-bank", bank.Topology);
        IcBankReplaceRequest local = bank.Banks[0];
        ExplicitMapping original = local.Mappings[0];
        ExplicitMapping[] mappings = [.. Enumerable.Range(0, 2).Select(index => new ExplicitMapping($"version-map-{index}",
            sequence - (100 * index), original.OperationKind, original.SourceBindingId, new ByteRange(original.SourceRange.Start + index, 1),
            original.TargetSpaceId, new ByteRange(original.TargetRange.Start + index, 1), original.OverlapPolicy, 1, original.Reason))];
        FirmwareArtifactPayload reference = new("reference-base", prepared.Banks[0].Reference.Bytes);
        IcRuleCompileRequest request = new([bank.ReferenceBinding with { Length = reference.LengthBytes }, .. local.TpSources],
            [.. mappings], ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(
                Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity).Run!, local.Processor))
        {
            FirmwareVersionEdit = edit,
            FirmwareVersionMap = prepared.Banks[0].LocalComposition.V2Details.Provenance.ResolvedMap,
        };
        V2RuntimeReferenceReplaceCompileRequest productRequest = new(request.Inputs.Select(static input =>
            new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)), mappings, request.FirmwareVersionEdit,
            local.Processor.Placement, local.Processor.WriteSections, local.Processor.Protocol);
        V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId].CompileRuntimeReferenceReplace(
            route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, identity.IcId, ExperienceIds.CtrlRamReplace,
            bank.Topology, [reference], productRequest);
        if (!expected.IsCompiled)
        {
            IcBankReplaceRequest first = local with
            {
                Mappings = request.Mappings,
                FirmwareVersionEdit = edit,
                FirmwareVersionMap = request.FirmwareVersionMap,
            };
            AssertBankBindingRefusal(identity, bank with { Banks = [first, bank.Banks[1]] }, expected.Issues);
        }
        return (expected, IcRuleCompiler.Compile(products.Catalog, rule, request));
    }
}
