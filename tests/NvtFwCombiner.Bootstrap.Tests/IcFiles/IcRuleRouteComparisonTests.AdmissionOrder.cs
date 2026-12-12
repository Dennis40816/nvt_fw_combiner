// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares composite refusals at the existing runtime source boundaries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Complete mapping admission precedes a missing processor protocol for single and cascade requests.</summary>
        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, false)]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(2, true)]
        public void RuntimeMappingRefusalPrecedesMissingProtocolWithCompleteV2Issues(int counterexample, bool cascade)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceRangeBoundary(3, 4, request => WithoutRuntimeProcessorProtocol(request with
                {
                    Mappings = counterexample switch
                    {
                        0 => [],
                        1 => request.Mappings,
                        2 => [ReferenceAdmissionMapping(request.Mappings[0], targetStart: request.Inputs[0].Length - 1)],
                        _ => throw new ArgumentOutOfRangeException(nameof(counterexample)),
                    },
                }), cascade);

            CompositionIssue[] issues = counterexample switch
            {
                0 => [new CompositionIssue("profile.v2.runtime-reference-replace.mapping-invalid",
                    "Runtime reference-replace compilation requires mappings for every concrete auxiliary source binding.", "mappings")],
                1 => [SourceRangeIssue("pinned-runtime")],
                _ => [SourceRangeIssue("pinned-runtime"), new CompositionIssue("profile.v2.runtime-reference-replace.target-out-of-bounds",
                    "Runtime reference-replace mapping target range escapes the resolved physical image map.", "pinned-runtime")],
            };
            Assert.False(expected.IsCompiled);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, expected.Issues, "V2.Issues"));
            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, error.CompilationIssues, "Binding.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, actual.GetIssues(), "Public.Issues"));
        }

        /// <summary>A valid mapping request still reaches the existing missing-protocol guard.</summary>
        [Fact]
        public void RuntimeValidMappingsRetainMissingProtocolGuard()
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual, _) =
                Comparison.CompileReferenceRangeBoundary(3, 3, WithoutRuntimeProcessorProtocol);
            BuiltInFirmwareSourceResult<CompiledComposition> missing = Comparison.Products.DynamicSource.Missing<CompiledComposition>(
                "Dynamic.ReferenceReplace.ProcessorProtocol");

            Assert.True(expected.IsCompiled);
            Assert.Empty(expected.Issues);
            Assert.Equal(missing, actual);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(missing.GetIssues(), actual.GetIssues(), "Public.Issues"));
        }

        /// <summary>An A mapping refusal precedes a B binding refusal regardless of caller bank order.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void EarlierBankMappingRefusalPrecedesLaterBankBindingWithCompleteV2Issues(bool reverse)
        {
            (CapabilityRouteIdentity identity, V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest seed) =
                Comparison.PrepareBankAdmission(reverse);
            ImmutableArray<IcResolvedInput> sources = [.. seed.Banks[0].TpSources.Select(static source => source with { Length = 3 })];
            ExplicitMapping original = seed.Banks[0].Mappings[0];
            IcBankReplaceCompileRequest request = seed with
            {
                BaseRequest = seed.BaseRequest with { Inputs = [seed.ReferenceBinding, .. sources] },
                Banks = [.. seed.Banks.Select(bank => bank with
                {
                    TpSources = sources,
                    Mappings = [new ExplicitMapping(bank.BankInstanceId == "a-bank" ? original.MappingId : "b-mapping",
                        original.Sequence, original.OperationKind, original.SourceBindingId, new ByteRange(0, 4),
                        original.TargetSpaceId, new ByteRange(original.TargetRange.Start, 4),
                        original.OverlapPolicy, original.Alignment, original.Reason)],
                })],
            };
            CompositionIssue issue = SourceRangeIssue(original.MappingId);

            Comparison.AssertBankBindingRefusal(identity, request, [issue]);
            Comparison.AssertMissingBankBReference(identity, prepared, request, issue.Message);
        }

        /// <summary>Reversing valid bank requests preserves the complete V2 composition, output and mutation ranges.</summary>
        [Fact]
        public async Task ReversedValidBankRequestsKeepCompleteV2Results()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            V2RuntimeReferenceBankReplaceRequest[] reversed = [.. BankSelectionSourceRequests(prepared, request).Reverse()];
            BuiltInAbCtrlRamRoute v2 = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();
            BuiltInAbCtrlRamRoute ic = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

            BuiltInFirmwareSourceResult<CompiledComposition> expected = v2.Compile(reversed);
            BuiltInFirmwareSourceResult<CompiledComposition> actual = ic.Compile(reversed);

            CompiledComposition compiled = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Available>(actual).Value;
            Assert.Empty(CompositionDifferences(expected.Require(), compiled));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.GetIssues(), actual.GetIssues(), "Public.Issues"));
            await AssertReleasedBankCompilationAsync(identity, prepared, request, compiled);
        }

        /// <summary>The earlier bank completes version-edit compilation before the later bank's binding is checked.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void EarlierBankCompilationRefusalPrecedesLaterBankBinding(bool reverse)
        {
            (CapabilityRouteIdentity identity, V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest seed) =
                Comparison.PrepareBankAdmission(reverse);
            IcBankReplaceCompileRequest request = seed with
            {
                Banks = [.. seed.Banks.Select(bank => bank.BankInstanceId == "a-bank" ? bank with
                {
                    FirmwareVersionEdit = VersionEdit(0),
                    FirmwareVersionMap = prepared.Banks[0].LocalComposition.V2Details.Provenance.ResolvedMap,
                } : bank)],
            };
            BankReplaceRouteBinding route = Comparison.Products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");
            FirmwareArtifactPayload reference = new(request.Reference.ArtifactId, prepared.Banks[0].Reference.Bytes);
            V2RuntimeReferenceReplaceCompileRequest replace = Assert.Single(BankSelectionSourceRequests(prepared, request),
                static bank => bank.BankInstanceId == "a-bank").Replace;

            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId].CompileRuntimeReferenceReplace(
                route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, identity.IcId, ExperienceIds.CtrlRamReplace,
                request.Topology, [reference], replace);

            CompositionIssue issue = new("profile.v2.runtime-reference-replace.firmware-version-edit-invalid",
                "CtrlRAM TP-version edits must bind exact source fields in one canonical firmware-config region.", "firmware-version");
            Assert.False(expected.IsCompiled);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issue, Assert.Single(expected.Issues), "Bank.V2.Issue"));
            Comparison.AssertBankBindingRefusal(identity, request, [issue]);
            Comparison.AssertMissingBankBReference(identity, prepared, request, issue.Message);
        }

        /// <summary>A valid A exposes B's missing reference in either caller order.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void EarlierBankSuccessExposesLaterBankBindingRefusal(bool reverse)
        {
            (CapabilityRouteIdentity identity, V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request) =
                Comparison.PrepareBankAdmission(reverse);

            Comparison.AssertMissingBankBReference(identity, prepared, request,
                "Bank-local Reference binding must identify the captured AB Reference and local capacity.");
        }
    }

    private static CompositionIssue SourceRangeIssue(string mappingId)
    {
        return new CompositionIssue("profile.v2.runtime-reference-replace.source-out-of-bounds",
            "Runtime reference-replace mapping source range escapes its concrete immutable binding.", mappingId);
    }

    private (CapabilityRouteIdentity Identity, V2RuntimeReferenceBankReplacePlan Prepared, IcBankReplaceCompileRequest Request)
        PrepareBankAdmission(bool reverse)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection selection) = BankProofSelection("NT51919", "2-8-ic");
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        return (identity, prepared, reverse ? request with { Banks = [.. request.Banks.Reverse()] } : request);
    }

    private void AssertMissingBankBReference(CapabilityRouteIdentity identity, V2RuntimeReferenceBankReplacePlan prepared,
        IcBankReplaceCompileRequest request, string message)
    {
        // The typed bank request shares one reference. Only the raw route can omit B's binding.
        V2RuntimeReferenceBankReplaceRequest[] ordered = [.. BankSelectionSourceRequests(prepared, request).Select(static bank =>
            bank.BankInstanceId == "b-bank" ? bank with { Replace = ChangeRawBankReferenceBindings(bank.Replace, 0) } : bank)];
        BuiltInAbCtrlRamRoute v2 = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();
        BuiltInAbCtrlRamRoute ic = products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

        ArgumentException expected = Assert.Throws<ArgumentException>(() => v2.Compile(ordered));
        BuiltInFirmwareSourceResult<CompiledComposition> actual = ic.Compile(ordered);

        Assert.Equal(message, expected.Message);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal;
        CompositionIssue[] issues = [new CompositionIssue("input.bank-reference.invalid", message, "replace-base")];
        Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, Assert.IsType<IcFileError>(refusal.IcError).CompilationIssues, "Bank.Issues"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, actual.GetIssues(), "Public.Issues"));
    }

    private static IcRuleCompileRequest WithoutRuntimeProcessorProtocol(IcRuleCompileRequest request)
    {
        return request with
        {
            Processors = request.Processors.ToImmutableDictionary(static pair => pair.Key,
                static pair => pair.Value with { Protocol = null }, StringComparer.Ordinal),
        };
    }
}
