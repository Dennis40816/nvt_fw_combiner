// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares a duplicate confined to one bank before shared-source set admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>A duplicate in either bank retains every V2 local binding issue while the base and other bank remain valid.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void OneBankDuplicateSourceRetainsCompleteV2BindingIssues(int bankIndex)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest seed, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            IcBankReplaceRequest bank = seed.Banks[bankIndex];
            IcBankReplaceCompileRequest request = seed with
            {
                Banks = seed.Banks.SetItem(bankIndex, bank with { TpSources = [.. bank.TpSources, bank.TpSources[0]] }),
            };
            BankReplaceRouteBinding route = Comparison.Products.FindBankDefinition(identity.RouteId)
                ?? throw new InvalidDataException("No bank route.");
            V2RuntimeReferenceReplaceCompileRequest replace = BankSelectionSourceRequests(prepared, request)[bankIndex].Replace;
            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId].CompileRuntimeReferenceReplace(
                route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, identity.IcId, ExperienceIds.CtrlRamReplace,
                seed.Topology, [new FirmwareArtifactPayload("reference-base", prepared.Banks[bankIndex].Reference.Bytes)], replace);

            IcFileResult<IcCompiledRulePlan> actual = IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request);

            Assert.False(expected.IsCompiled);
            Assert.Equal("profile.v2.runtime-reference-replace.binding-invalid", Assert.Single(expected.Issues).Code);
            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error;
            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Equal(expected.Issues[0].Code, error.Subject);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Bank.Compiler.Issues"));
            Assert.Equal(seed.BaseRequest, request.BaseRequest);
            Assert.Equal(seed.Banks[1 - bankIndex], request.Banks[1 - bankIndex]);
            IcCompiledRulePlan accepted = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, seed)).Value;
            Assert.Empty(NeutralPlanComparison.Compare(prepared.Plan, accepted.Plan));
        }
    }
}
