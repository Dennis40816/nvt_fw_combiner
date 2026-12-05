// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves V2 bank compilation when runtime placement policy is omitted.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Exercises other ICs, counts and bank selections through both compilation entries.</summary>
    public static TheoryData<string, int, string> NullPolicyBankSelections()
    {
        TheoryData<string, int, string> cases = [];
        string[] ics = ["NT51919", "NT51929", "NT51932", "NT51950", "NT51951"];
        string[] selections = ["a", "b", "both"];
        foreach (string ic in ics)
        {
            int[] counts = ic is "NT51950" or "NT51951" ? [1, 2] : [1, 2, 3, 4, 5, 6, 7, 8];
            foreach (int count in counts)
            {
                foreach (string banks in selections)
                {
                    cases.Add(ic, count, banks);
                }
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Null policy retains complete composition and issues through the source callback.</summary>
        [Theory]
        [MemberData(nameof(NullPolicyBankSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void NullPolicySourceCompilationMatchesV2(string ic, int count, string banks)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(banks);
            (CapabilityRouteIdentity identity, IcRuleSelection _,
                V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request) = Comparison.PrepareNullPolicyBank(ic, count, banks);
            BuiltInFirmwareSourceResult<CompiledComposition> baseline = new V2BuiltInFirmwareSource()
                .ReadAbCtrlRamRoute(identity, request.Reference).Require().Compile(BankSelectionSourceRequests(expected, request));
            CompiledComposition compiledBaseline = baseline.Require();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);

            BuiltInFirmwareSourceResult<CompiledComposition> actual = source
                .ReadAbCtrlRamRoute(identity, request.Reference).Require().Compile(BankSelectionSourceRequests(expected, request));

            Comparison.CapturedOutput.WriteLine($"source result: {actual}; issues: {CompositionExecutionTestSupport.FormatIssues(actual.GetIssues())}");
            Assert.Empty(IcContractStructuralComparer.AllDifferences(baseline.GetIssues(), actual.GetIssues(), "issues"));
            List<PlanDifference> differences = CompositionDifferences(compiledBaseline, actual.Require());
            Assert.True(MatchesExpectedDifferences(identity.RouteId, [.. differences]), string.Join("; ", differences));
        }

        /// <summary>Null policy retains complete plan, sections, validations and ranges through direct bank compilation.</summary>
        [Theory]
        [MemberData(nameof(NullPolicyBankSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void NullPolicyDirectBankCompilationMatchesV2(string ic, int count, string banks)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(banks);
            (CapabilityRouteIdentity _, IcRuleSelection selection,
                V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request) = Comparison.PrepareNullPolicyBank(ic, count, banks);

            IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request);

            Comparison.CapturedOutput.WriteLine($"direct result: {result}");
            IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(result).Value;
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Empty(Comparison.CompareBankValidations(expected, actual));
        }

        /// <summary>The existing executable harness compares complete synthetic output, never Golden evidence.</summary>
        [Fact]
        public async Task NullPolicySyntheticCompleteOutputMatchesV2()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection _,
                V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request) = Comparison.PrepareNullPolicyBank("NT51929", 2, "a");
            using TempWorkspace workspace = TempWorkspace.Create("null-policy-synthetic-output");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(identity.IcId, 2, workspace);
            (prepared, request) = RebindReleasedBankReference(identity, prepared, request, inputs[CompositionSlotIds.ReplaceBase]);
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            CompiledComposition expected = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require()
                .Compile(BankSelectionSourceRequests(prepared, request)).Require();
            CompiledComposition actual = source.ReadAbCtrlRamRoute(identity, request.Reference).Require()
                .Compile(BankSelectionSourceRequests(prepared, request)).Require();

            await AssertReleasedCompositionAsync(expected, actual,
                prepared.CreateExecutionInput(BankComparisonSources(prepared)), request.Topology.ChipCount);

            Comparison.CapturedOutput.WriteLine("Complete synthetic output and mutation trace equal using the existing external processor harness; not Golden.");
        }

        /// <summary>The staged host accepts mapped bytes and refuses the first unmapped byte without widening authority.</summary>
        [Theory]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(2, false)]
        public async Task NullPolicyExternalChangedRangeAuditRemainsEnforced(int relativeOffset, bool allowed)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection,
                V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request) = Comparison.PrepareNullPolicyBank("NT51929", 2, "a");
            using TempWorkspace workspace = TempWorkspace.Create("null-policy-synthetic-audit");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(identity.IcId, 2, workspace);
            (prepared, request) = RebindReleasedBankReference(identity, prepared, request, inputs[CompositionSlotIds.ReplaceBase]);
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request)).Value;
            CompositionOperation operation = Assert.Single(compiled.Plan.OrderedOperations,
                static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
            ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(operation.ExternalProcessorInvocation);
            ByteRange mapped = request.Banks[0].Mappings[0].TargetRange;
            ByteRange changed = new(checked(mapped.Start + relativeOffset), 1);
            Assert.Equal(allowed, new ChangedRangePolicy(invocation.AllowedWriteRanges).Evaluate([changed]).IsAllowed);
            byte[] input = prepared.Banks[0].Reference.Bytes.ToArray();
            byte[] original = [.. input];
            byte replacement = (byte)(input[checked((int)changed.Start)] ^ 0xFF);
            byte[] staged = [replacement];
            IExternalProcessor processor = Assert.IsType<IExternalProcessor>(
                ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, exactMatch: false);

            ExternalProcessorResult result = await processor.TransformAsync(new ExternalProcessorRequest(
                $"null-policy-audit-{Guid.NewGuid():N}", invocation.ProcessorId, invocation.ToolBindingId,
                input, invocation.AllowedWriteRanges, stagedSources: [new ExternalProcessorStagedSource(changed, staged)],
                resolvedIcCount: 2, protocolPlan: invocation.ProtocolPlan), TestContext.Current.CancellationToken);

            Comparison.CapturedOutput.WriteLine($"external audit result: {result.Succeeded}; issues: {CompositionExecutionTestSupport.FormatIssues(result.Issues)}");
            Assert.True(allowed == result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Issues));
            Assert.NotEmpty(result.ExecutedCommands);
            Assert.Equal(original, input);
            Assert.Equal(allowed ? Array.Empty<string>() : ["external-tool.write-range.violation"],
                result.Issues.Select(static issue => issue.Code));
            Assert.All(result.Issues, issue => Assert.Contains($"0x{changed.Start:X}-0x{changed.Start:X}", issue.Message, StringComparison.Ordinal));
            Assert.Equal(allowed ? replacement : default,
                result.OutputBytes.IsEmpty ? default : result.OutputBytes.Span[checked((int)changed.Start)]);
            Assert.Equal(!allowed, result.OutputBytes.IsEmpty);
            Assert.Empty(NeutralPlanComparison.Compare(prepared.Plan, compiled.Plan));
            Comparison.CapturedOutput.WriteLine($"synthetic external audit {operation.TargetSpaceId} [0x{changed.Start:X},0x{changed.EndExclusive:X}): allowed={allowed}");
        }

        /// <summary>The old local alias request lacks V2's canonical marker artifact and retains its IC refusal.</summary>
        [Fact]
        public void NullPolicyDeclaredPlacementOldRequestRetainsV2PreparationRefusal()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection, V2RuntimeReferenceBankReplacePlan prepared,
                IcBankReplaceCompileRequest bankRequest) = Comparison.PrepareNullPolicyBank("NT51929", 2, "a");
            BankReplaceRouteBinding route = Comparison.Products.FindBankDefinition(identity.RouteId)
                ?? throw new InvalidDataException("No exact bank route.");
            ExternalProcessorProtocolPlan protocol = new("synthetic", "work.bin",
                [new ExternalProcessorProtocolCommand("synthetic-command", ["--synthetic"], [], false)]);
            ExplicitMapping mapping = new("map-normal", 0, ExplicitMappingOperationKind.ReplaceRange,
                "source", new ByteRange(0, 2), "output-image", new ByteRange(0x21B90, 2),
                OverlapPolicy.Reject, 1, "Synthetic mapping");
            V2RuntimeReferenceReplaceCompileRequest request = new(
                [new V2ExplicitMappingInputBinding("reference", "reference-base", 0x40000),
                 new V2ExplicitMappingInputBinding("source", "ctrlram-source", 2)], [mapping], processorProtocolPlan: protocol);
            V2CompositionPlanCompileResult result = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId]
                .CompileRuntimeReferenceReplace(route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, "NT51929",
                    ExperienceIds.CtrlRamReplace, new TopologySelection(2, "cascade", TopologySelectionSource.Requested, "ic-count"), request);
            V2CompositionPlanCompileResult withAliasArtifact = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId]
                .CompileRuntimeReferenceReplace(route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, "NT51929",
                    ExperienceIds.CtrlRamReplace, bankRequest.Topology,
                    [new FirmwareArtifactPayload("reference", prepared.Banks[0].Reference.Bytes)], request);
            IcRuleSelection local = IcRuleCompiler.SelectBankLocal(Comparison.Products.Catalog, selection, "a-bank", bankRequest.Topology);
            IcRuleCompileRequest icRequest = new(
                [.. request.Bindings.Select(static binding => new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))],
                [mapping], ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(local.Plan.Steps[0].Run!,
                    new IcResolvedProcessor("synthetic-processor", "synthetic-tool", protocol, OverlapPolicy.ReplaceExisting)));
            IcFileResult<IcCompiledRulePlan> actual = IcRuleCompiler.Compile(Comparison.Products.Catalog, local, icRequest);

            Comparison.CapturedOutput.WriteLine(CompositionExecutionTestSupport.FormatIssues(result.Issues));
            Comparison.CapturedOutput.WriteLine(CompositionExecutionTestSupport.FormatIssues(withAliasArtifact.Issues));
            Assert.False(result.IsCompiled);
            Assert.False(withAliasArtifact.IsCompiled);
            Assert.Null(result.CompiledComposition);
            Assert.Null(withAliasArtifact.CompiledComposition);
            Assert.Equal("profile.v2.compile.preparation-not-admitted", Assert.Single(result.Issues).Code);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(result.Issues, withAliasArtifact.Issues, "issues"));
            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error;
            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("placed-write", error.Subject);
        }

        /// <summary>The partial-bank request with A policy omitted and B policy retained compiles as V2 does.</summary>
        [Theory]
        [InlineData("NT51950")]
        [InlineData("NT51951")]
        public void NullPolicyPartialCascadeOldRequestMatchesV2(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            (CapabilityRouteIdentity identity, IcRuleSelection selection, V2RuntimeReferenceBankReplacePlan prepared,
                IcBankReplaceCompileRequest request) = Comparison.PrepareNullPolicyBank(ic, 2, "both");
            ExternalProcessorProtocolPlan protocol = new("synthetic", "work.bin",
                [new ExternalProcessorProtocolCommand("synthetic-command", ["--synthetic"], [], false)]);
            V2RuntimeReferenceReplacePostbuildPolicy bPolicy = new("synthetic-placement", null, null, null,
                new ByteRange(0x36000, 0x780), new ByteRange(0x36000, 0x780), 0x36000, 0x780,
                "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");
            ExplicitMapping mapping = new("replace-nf", 1, ExplicitMappingOperationKind.ReplaceRange,
                "source", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
                new ByteRange(request.Banks[0].Mappings[0].TargetRange.Start, 2), OverlapPolicy.Reject, 1,
                "Synthetic bank admission mapping.");
            IcResolvedInput source = new("source", "ctrlram-source", 2);
            request = request with
            {
                BaseRequest = request.BaseRequest with { Inputs = [request.ReferenceBinding, source] },
                Banks = [.. request.Banks.Select(bank => bank with
                {
                    Mappings = [mapping],
                    TpSources = [source],
                    // V2 owns the processor identity, so keep the resolved one and replace only the old protocol and policy.
                    Processor = bank.Processor with
                    {
                        Protocol = protocol,
                        OverlapPolicy = OverlapPolicy.ReplaceExisting,
                        Placement = bank.BankInstanceId == "a-bank" ? null : bPolicy,
                    },
                })],
            };
            byte[] bytes = new byte[request.Reference.Bytes.Length];
            int delta = bytes.Length / 2;
            Assert.All<int>([0, delta], bank =>
            {
                bytes[bank + 0x36017] = 2;
                byte[] marker = [0x00, 0x4E, 0x56, 0x54];
                marker.CopyTo(bytes, bank + 0x36FFC);
                WriteAddress(bytes, bank + 0xA038, 0x22200);
                WriteAddress(bytes, bank + 0xA100, bank + 0xA200);
                WriteAddress(bytes, bank + 0xA110, bank + 0xB000);
                WriteAddress(bytes, bank + 0xA120, bank + 0x30000);
            });

            (prepared, request) = RebindReleasedBankReference(identity, prepared, request, bytes);

            Assert.Empty(prepared.Banks[0].LocalComposition.V2Details.Provenance.ValidationRequirements);
            Assert.Equal(2, prepared.Banks[1].LocalComposition.V2Details.Provenance.ValidationRequirements.Count);
            Comparison.CapturedOutput.WriteLine($"Exact old request: {ic}, count=2, Both; A policy=null, B policy=synthetic-placement.");
            Comparison.CapturedOutput.WriteLine(string.Join("; ", prepared.Banks.SelectMany(static bank =>
                bank.LocalComposition.V2Details.Provenance.ValidationRequirements)));
            Comparison.WriteNullPolicyEvidence(prepared.Plan);

            IcFileResult<IcCompiledRulePlan> compiled = IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request);
            Comparison.CapturedOutput.WriteLine($"direct result: {compiled}");
            IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(compiled).Value;
            Assert.Empty(NeutralPlanComparison.Compare(prepared.Plan, actual.Plan));
            Assert.Empty(Comparison.CompareBankValidations(prepared, actual));
        }
    }

    private void WriteNullPolicyEvidence(CompositionPlan plan)
    {
        output.WriteLine($"V2 plan fingerprint: {CompiledComposition.FingerprintRulePlan(plan)}");
        output.WriteLine(string.Join("; ", plan.Initializations.Select(static initial => initial.ToString())));
        output.WriteLine(string.Join("; ", plan.OrderedOperations.Select(static operation =>
            $"{operation.OperationId} {operation.Kind} {operation.TargetSpaceId} " + string.Join(", ",
                operation.DeclaredWriteRanges.Select(static range => $"[0x{range.Start:X},0x{range.EndExclusive:X})")))));
    }

    private (CapabilityRouteIdentity Identity, IcRuleSelection Selection,
        V2RuntimeReferenceBankReplacePlan Expected, IcBankReplaceCompileRequest Request) PrepareNullPolicyBank(
        string ic, int count, string banks)
    {
        string variant = count == 1 ? "1-ic" : ic is "NT51950" or "NT51951" ? "2-ic" : "2-8-ic";
        (CapabilityRouteIdentity identity, IcRuleSelection seed) = BankProofSelection(ic, variant);
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, ic, seed.Binding.Id, seed.Facts.SetItem("ic-count", IcFactValue.Integer(count))
                .SetItem("setting.banks", IcFactValue.String(banks)))).Value;
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, selection, 0, false, out string blocker, mappingRegionId: "normal-ctrlram")
                ?? throw new InvalidDataException(blocker);
        request = request with
        {
            Banks = [.. request.Banks.Select(static bank => bank with { Processor = bank.Processor with { Placement = null } })],
        };
        (prepared, request) = RebindReleasedBankReference(identity, prepared, request, request.Reference.Bytes.ToArray());
        Assert.All(request.Banks, static bank =>
        {
            Assert.Null(bank.Processor.Placement);
            Assert.NotNull(bank.Processor.Protocol);
        });
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(products.Catalog, selection, request.Banks[0].BankInstanceId, request.Topology);
        ByteRange normalPrefix = new(local.Layout.Regions["normal-ctrlram"].Range.Start, 2);
        Assert.All(request.Banks, bank => Assert.Equal(normalPrefix, Assert.Single(bank.Mappings).TargetRange));
        Assert.All(prepared.Banks, bank => Assert.DoesNotContain(bank.LocalComposition.V2Details.Provenance.ValidationRequirements,
            static validation => validation is CompiledFirmwareConfigBackupPlacementAuthorityValidation or
                CompiledFirmwareConfigBackupExpectedAddressValidation));
        output.WriteLine($"synthetic compile: {ic}, count={count}, banks={banks}");
        output.WriteLine(string.Join("; ", prepared.Plan.OrderedOperations.Select(operation =>
            operation.OperationId + " " + operation.TargetSpaceId + " " + string.Join(", ", operation.DeclaredWriteRanges.Select(
                static range => $"[0x{range.Start:X},0x{range.EndExclusive:X})")))));
        return (identity, selection, prepared, request);
    }
}
