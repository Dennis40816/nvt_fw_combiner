// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares request admission and complete execution results for the early switch review boundaries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group03
    {
        /// <summary>A capture changes output capacity only when V2 admits its noncanonical resolution capacity.</summary>
        [Theory]
        [InlineData(0x80001, null)]
        [InlineData(0x80001, 0x80000L)]
        [InlineData(0x80000, null)]
        [InlineData(0x80000, 0x80000L)]
        [InlineData(0x80001, 0x80001L)]
        [InlineData(0x7FFFF, null)]
        [InlineData(0x7FFFF, 0x80000L)]
        [InlineData(0x40000, null)]
        [InlineData(0x40000, 0x80000L)]
        public void AbCaptureCapacityRequestMatchesCompleteV2Result(int length, long? requestedCapacity)
        {
            CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.AbMerge, "1-ic", "nt51950-ab-merge-maps");
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("dp-ab-input", new byte[length])];
            string[] slots = ["dp-ab-input", "tp-a-input", "tp-b-input"];
            TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(1);
            BuiltInV2DynamicCompilationAdapter v2 = new();
            ICanonicalDynamicCompilationAdapter ic = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            v2.Compile(identity, requestedCapacity, captures, slots, out CompiledComposition? expected, out _,
                out IReadOnlyList<CompositionIssue> expectedIssues, topology);
            ic.Compile(identity, requestedCapacity, captures, slots, out CompiledComposition? actual, out _,
                out IReadOnlyList<CompositionIssue> actualIssues, topology);

            Assert.Empty(expectedIssues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "Compile.Issues"));
            Assert.NotNull(expected);
            Assert.NotNull(actual);
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Equal(expected.Plan.OrderedOperations.Select(static operation => operation.Reason),
                actual.Plan.OrderedOperations.Select(static operation => operation.Reason));
            Assert.Equal(expected.Plan.OutputInitialization.Capacity, actual.Plan.OutputInitialization.Capacity);
            Assert.Empty(CompareNeutralExecution(TransportPlan(expected.Plan), TransportPlan(actual.Plan)));
            Dictionary<string, byte[]> inputs = expected.Plan.AddressSpaces
                .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .ToDictionary(static space => space.AddressSpaceId, static space => new byte[checked((int)space.Length)], StringComparer.Ordinal);
            inputs["dp-ab-input"] = captures[0].Bytes.ToArray();
            CompositionExecutionInput executionInput = new(inputs);

            CompositionExecutionResult before = CompositionEngine.Execute(TransportPlan(expected.Plan), executionInput);
            CompositionExecutionResult after = CompositionEngine.Execute(TransportPlan(actual.Plan), executionInput);

            Assert.Equal(length != expected.Plan.OutputInitialization.Capacity
                ? CompositionExecutionStatus.Failed : CompositionExecutionStatus.Succeeded, before.Status);
            Assert.Equal(before.Status, after.Status);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(before.Issues, after.Issues, "Execution.Issues"));
            Assert.Equal(before.OutputBytes.ToArray(), after.OutputBytes.ToArray());
            Comparison.CapturedOutput.WriteLine($"capture={length}; requested={requestedCapacity}; compileIssues={expectedIssues.Count}/{actualIssues.Count}; " +
                $"capacity={expected.Plan.OutputInitialization.Capacity}/{actual.Plan.OutputInitialization.Capacity}; " +
                $"execution={before.Status}/{after.Status}; outputBytes={before.OutputBytes.Length}/{after.OutputBytes.Length}");
        }

        /// <summary>Canonical AB validation admits exactly the reference length accepted by V2.</summary>
        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        [InlineData(1)]
        public void AbReferenceLengthMatchesCompleteV2Validation(int lengthDelta)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51929", "1-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            BuiltInAbCtrlRamRoute route = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();
            byte[] bytes = new byte[checked((int)request.Reference.LengthBytes + lengthDelta)];
            request.Reference.Bytes[..Math.Min(bytes.Length, request.Reference.Bytes.Length)].CopyTo(bytes);

            AbReferenceValidation expected = new V2BuiltInFirmwareSource().ValidateAbReference(prepared.AbLayout, bytes);
            AbReferenceValidation actual = Comparison.Products.DynamicSource.ValidateAbReference(route.Layout, bytes);

            Assert.Equal(lengthDelta == 0, expected.HasTrustedAbStructure);
            Assert.Equal(lengthDelta == 0, expected.Issues.Count == 0);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual, "Validation"));
        }

        /// <summary>Map and topology admission precedes one ordinal-distinct unknown-slot issue.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AbUnknownSlotOrderAndDuplicatesMatchCompleteV2Issues(bool invalidTopology)
        {
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            string[] slots = ["tp-a-input", "tp-b-input", "unknown-input", "unknown-input"];
            TopologySelection? topology = invalidTopology ? IcNumberSelectionTokens.NumberSelectorTopology(1) : null;
            BuiltInV2DynamicCompilationAdapter v2 = new();
            ICanonicalDynamicCompilationAdapter ic = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            v2.Compile(identity, 0x100000, [], slots, out CompiledComposition? expected, out _,
                out IReadOnlyList<CompositionIssue> expectedIssues, topology);
            ic.Compile(identity, 0x100000, [], slots, out CompiledComposition? actual, out _,
                out IReadOnlyList<CompositionIssue> actualIssues, topology);

            Assert.Null(expected);
            Assert.Null(actual);
            CompositionIssue issue = Assert.Single(expectedIssues);
            Assert.Equal(invalidTopology ? "profile.v2.compile.topology-not-declared" : "profile.v2.plan.input-selection-invalid", issue.Code);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "Compile.Issues"));
        }

        /// <summary>Every unknown slot survives admission in ordinal-distinct request order.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AbUnrelatedUnknownSlotsMatchCompleteV2Result(bool unrelatedOnly)
        {
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            string[] slots = unrelatedOnly ? ["unrelated-input", "unrelated-input"]
                : ["tp-a-input", "tp-b-input", "unknown-input", "unrelated-input", "unknown-input", "unrelated-input"];
            BuiltInV2DynamicCompilationAdapter v2 = new();
            ICanonicalDynamicCompilationAdapter ic = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            v2.Compile(identity, 0x100000, [], slots, out CompiledComposition? expected, out MetadataPlanDefinition? expectedMetadata,
                out IReadOnlyList<CompositionIssue> expectedIssues);
            ic.Compile(identity, 0x100000, [], slots, out CompiledComposition? actual, out MetadataPlanDefinition? actualMetadata,
                out IReadOnlyList<CompositionIssue> actualIssues);

            Assert.Null(expected);
            Assert.Null(actual);
            Assert.Null(expectedMetadata);
            Assert.Null(actualMetadata);
            Assert.Equal(unrelatedOnly ? 1 : 2, expectedIssues.Count);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "Compile.Issues"));
            Comparison.CapturedOutput.WriteLine($"unknownSlots={string.Join(',', slots)}; issues={string.Join(';', expectedIssues)}; " +
                "plan/capacity/execution/output=absent on both routes");
        }

        /// <summary>Public map-set identities resolve to a physical map before topology admission.</summary>
        [Theory]
        [InlineData("NT51928", ExperienceIds.StandardMerge)]
        [InlineData("NT51925", ExperienceIds.StandardMerge)]
        [InlineData("NT51950", ExperienceIds.AbMerge)]
        public void MergeMapSetTopologyAdmissionMatchesCompleteV2Result(string icId, string workflowId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            ArgumentNullException.ThrowIfNull(workflowId);
            (CapabilityRouteIdentity identity, IcPublishedRoute _, IcRuleSelection[] selections,
                FirmwareFamilyResolutionDefinition _) = Comparison.MapBoundPublicationCase(icId, workflowId);
            IcRuleSelection selection = selections.First(candidate => workflowId != ExperienceIds.AbMerge ||
                IcBuiltInFirmwarePublication.MatchesDeclaredCommonAbFormat(candidate,
                    IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, candidate)));
            string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, selection);
            string[] slots = [.. IcContractProjector.ProjectActiveInputSlotIds(selection, Assert.IsType<IcViewContract>(selection.Contract))];
            TopologySelection? topology = workflowId == ExperienceIds.AbMerge ? IcNumberSelectionTokens.NumberSelectorTopology(1) : null;
            FirmwareArtifactPayload[] captures = icId == "NT51925"
                ? [new FirmwareArtifactPayload("dp-input", new byte[0x40000]),
                    new FirmwareArtifactPayload("tp-input", Nt51925MapClassificationTests.CreateReference(1, 0x30000))]
                : [];
            BuiltInV2DynamicCompilationAdapter v2 = new();
            ICanonicalDynamicCompilationAdapter ic = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            v2.Compile(identity, selection.Layout.Size.Length, captures, slots, out CompiledComposition? expected, out _,
                out IReadOnlyList<CompositionIssue> expectedIssues, topology);
            ic.Compile(identity, selection.Layout.Size.Length, captures, slots, out CompiledComposition? actual, out _,
                out IReadOnlyList<CompositionIssue> actualIssues, topology);

            Assert.NotEqual(identity.MapVariant, mapId);
            Assert.Empty(expectedIssues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "Compile.Issues"));
            Assert.NotNull(expected);
            Assert.NotNull(actual);
            Assert.Equal(mapId, actual.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Equal(expected.Plan.OutputInitialization.Capacity, actual.Plan.OutputInitialization.Capacity);
            Assert.Empty(CompareNeutralExecution(TransportPlan(expected.Plan), TransportPlan(actual.Plan)));
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
                BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused>(
                new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource).ReadDynamicPhysicalFacts(identity, selection, [], topology)).Refusal;
            Assert.Equal("Dynamic.Physical.DeclaredMapOwnerAndCapture", refusal.Fact);
            Comparison.CapturedOutput.WriteLine($"{identity.RouteId} -> {mapId}; compile issues=0/0; plan/capacity/transport bytes equal; " +
                "direct map-set physical lookup refuses before First");
        }
    }
}
