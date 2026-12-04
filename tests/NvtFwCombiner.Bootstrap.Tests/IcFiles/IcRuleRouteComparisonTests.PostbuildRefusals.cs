// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves V2 postbuild admission and its stage order through both IC boundaries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Postbuild counterexamples retain every V2 issue, including earlier compound mapping and version refusals.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        public void RuntimePostbuildRefusalMatchesCompleteV2Issues(int counterexample)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompilePostbuildAdmissionBoundary(counterexample);

            Assert.False(expected.IsCompiled);
            Assert.NotEmpty(expected.Issues);
            string expectedCode = counterexample switch
            {
                7 => "profile.v2.runtime-reference-replace.mapping-invalid",
                8 => "profile.v2.runtime-reference-replace.firmware-version-edit-invalid",
                _ => "profile.v2.runtime-reference-replace.processor-required",
            };
            Assert.Contains(expected.Issues, issue => issue.Code == expectedCode);
            Assert.Equal(expected.IsCompiled, actual is BuiltInFirmwareSourceResult<CompiledComposition>.Available);
            Assert.Equal(expected.IsCompiled, binding is IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success);
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Binding.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, refusal.CompilationIssues, "Source.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
        }

        /// <summary>A single-chip request cannot carry a cascade postbuild policy.</summary>
        [Fact]
        public void RuntimeSinglePostbuildRefusalMatchesCompleteV2Issues()
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceAdmissionBoundary(seed =>
                {
                    string run = Assert.Single(seed.Processors.Keys);
                    ByteRange authority = new(seed.Mappings[0].TargetRange.EndExclusive, 1);
                    V2RuntimeReferenceReplacePostbuildPolicy policy = new("single-postbuild", null, null, null,
                        authority, authority, authority.Start, authority.Length,
                        "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");
                    return seed with { Processors = seed.Processors.SetItem(run, seed.Processors[run] with { Placement = policy }) };
                });

            Assert.False(expected.IsCompiled);
            CompositionIssue issue = Assert.Single(expected.Issues);
            Assert.Equal("profile.v2.runtime-reference-replace.processor-required", issue.Code);
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Binding.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
        }

        /// <summary>Legal cascade placement with optional complete source evidence retains the complete V2 plan and validations.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RuntimePostbuildAdmissionRetainsV2Plan(bool fullSources)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompilePostbuildAdmissionBoundary(-1, fullSources);

            Assert.True(expected.IsCompiled);
            Assert.Empty(expected.Issues);
            Assert.Empty(actual.GetIssues());
            CompiledComposition v2 = Assert.IsType<CompiledComposition>(expected.CompiledComposition);
            (IcCompiledRulePlan plan, IcPublishedPlanBinding admitted) =
                Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(binding).Value;
            Assert.Equal(IcPublishedPlanBindingKind.Runtime, admitted.Kind);
            Assert.Empty(NeutralPlanComparison.Compare(v2.Plan, plan.Plan));
            Assert.Empty(NeutralPlanComparison.Compare(v2.Plan, actual.Require().Plan));
            Assert.Empty(NeutralPlanComparison.CompareValidations(v2.V2Details.Provenance.ValidationRequirements, plan.Validations));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(v2.Plan), admitted.PlanFingerprint);
        }
    }

    private (V2CompositionPlanCompileResult V2, BuiltInFirmwareSourceResult<CompiledComposition> Ic,
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> Binding) CompilePostbuildAdmissionBoundary(
        int counterexample, bool fullSources = false)
    {
        CapabilityRouteIdentity identity = products.Policy.Routes.First(static row => row.Identity.IcId == "NT51951" &&
            row.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && row.Identity.IcCountVariant == "2-ic" &&
            row.Identity.MapVariant == "nt51951-ctrlram-fw1x-cascade-full-flash").Identity;
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        LegacyCombinerPostbuildCommandPlan command = BuiltInPostbuildProfileCatalog.GetProfiles(identity.IcId)
            .First(profile => profile.ProcessorId == definition.Route.Key.PostbuildProcessorId).ResolvePlan(definition.Selector, 2);
        V2RuntimeReferenceReplacePostbuildPolicy policy = Assert.IsType<V2RuntimeReferenceReplacePostbuildPolicy>(
            IcRuleRouteComparisonFixture.CreatePlacementPolicy(command, command.TopologyCount));
        ByteRange diff = Assert.Single(definition.Map.Regions, static region => region.RegionId == "diff-ctrlram").Range;
        return CompileReferenceAdmissionBoundary(seed =>
        {
            IcRuleCompileRequest request = counterexample switch
            {
                7 => ChangeMappingAdmission(seed, 10),
                8 => ChangeMappingAdmission(seed, 9),
                _ => seed,
            };
            string run = Assert.Single(request.Processors.Keys);
            ExplicitMapping original = seed.Mappings[0];
            ByteRange authority = counterexample switch
            {
                3 => original.TargetRange,
                4 => new ByteRange(definition.Map.CapacityBytes, policy.FirmwareConfigBackupLength),
                5 => new ByteRange(0, policy.FirmwareConfigBackupLength),
                _ => policy.DeclaredProcessorAuthority,
            };
            bool validatesSource = counterexample is 0 or 1 or 2 or 6 or 7 or 8;
            ByteRange resolvedAuthority = counterexample is 3 or 4 or 5 ? authority : policy.ResolvedProcessorAuthority;
            long backupStart = counterexample is 3 or 4 or 5 ? authority.Start : policy.ExpectedFirmwareConfigBackupStart;
            V2RuntimeReferenceReplacePostbuildPolicy placement = counterexample == -1 ? policy : new(
                policy.PolicyId,
                validatesSource ? counterexample == 0 ? "unknown-source" : original.SourceBindingId : null,
                validatesSource ? [counterexample == 2 ? new ByteRange(1, 1) : new ByteRange(0, 4)] : null,
                validatesSource ? CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder : null,
                authority, resolvedAuthority, backupStart, Math.Min(authority.Length, policy.FirmwareConfigBackupLength),
                policy.InvalidPlacementIssueCode, policy.InactiveMutationIssueCode, policy.UnexpectedPlacementIssueCode);
            if (counterexample == 6)
            {
                request = request with
                {
                    Mappings = [new ExplicitMapping(original.MappingId, original.Sequence,
                        original.OperationKind, original.SourceBindingId, original.SourceRange, original.TargetSpaceId,
                        new ByteRange(diff.Start, original.TargetRange.Length), original.OverlapPolicy, original.Alignment, original.Reason)]
                };
            }
            if (fullSources)
            {
                (V2ExplicitMappingInputBinding[] inputs, ExplicitMapping[] mappings, V2RuntimeReferenceReplacePostbuildPolicy? complete) =
                    IcRuleRouteComparisonFixture.CreateFullSourceInputs(identity.IcId, new byte[checked((int)definition.Map.CapacityBytes)],
                        command, 0, command.Branch);
                request = request with
                {
                    Inputs = [.. inputs.Select(static input => new IcResolvedInput(input.BindingId, input.SlotId, input.ExactLengthBytes))],
                    Mappings = [.. mappings],
                };
                placement = Assert.IsType<V2RuntimeReferenceReplacePostbuildPolicy>(complete);
            }
            return request with { Processors = request.Processors.SetItem(run, request.Processors[run] with { Placement = placement }) };
        }, cascade: true, route: identity);
    }
}
