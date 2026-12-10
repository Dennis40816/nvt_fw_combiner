// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Replaces native AB structural parity with synthetic byte and processor-contract proofs.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs synthetic native AB public-entry and proof counterexamples.</summary>
    public sealed partial class Group05
    {
        /// <summary>Synthetic native AB retains actual DP/LDC captures without enforcing a template size.</summary>
        [Theory]
        [Trait("Evidence", "SyntheticOracle")]
        [InlineData(false, 0)]
        [InlineData(false, 1)]
        [InlineData(true, 1)]
        [InlineData(true, 0x100001)]
        public void SyntheticNativeAbPublicationRetainsCapturedLengths(bool includeDp, int ldcLength)
        {
            // Synthetic origin: lengths only, no firmware data or Golden claim.
            const string syntheticOrigin = "synthetic-native-ab-public-capture-lengths";
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            List<string> slots = ["tp-a-input", "tp-b-input"];
            List<FirmwareArtifactPayload> captures = [];
            if (includeDp)
            {
                slots.Add("dp-ab-input");
                captures.Add(new FirmwareArtifactPayload("dp-ab-input", new byte[1]));
            }
            if (ldcLength > 0)
            {
                slots.Add("ldc-input");
                captures.Add(new FirmwareArtifactPayload("ldc-input", new byte[ldcLength]));
            }
            CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource)
                .CompileMapBoundPublication(identity, 0x100000, captures, slots, null, null).Require();

            Assert.True(actual.Composition.Plan.OutputInitialization.Capacity == Math.Max(0xB7000, ldcLength), syntheticOrigin);
            Assert.Equal(slots.Order(StringComparer.Ordinal), actual.Composition.V2Details.InputContract.Slots
                .Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
            Assert.All(captures, capture => Assert.Equal(capture.LengthBytes, Assert.Single(actual.Composition.Plan.AddressSpaces,
                space => space.AddressSpaceId == capture.ArtifactId).Length));
        }

        /// <summary>Synthetic proof refuses a candidate that drops the last combiner write-back.</summary>
        [Fact]
        [Trait("Evidence", "SyntheticOracle")]
        public void SyntheticNativeAbProofDetectsMissingWriteback()
        {
            (IcRuleCatalog catalog, IcRuleSelection selection) = Comparison.EnvelopeSelection("NT51951",
                "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks-overlay");
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            CompiledComposition baseline = Comparison.CompileSelectedAb(identity, selection);
            IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog,
                selection, AbEnvelopeRequest(catalog, selection, 0x100000))).Value;
            CompositionPlan changed = new(candidate.Plan.Initializations, candidate.Plan.OutputSpaceId, candidate.Plan.AddressSpaces,
                candidate.Plan.OrderedOperations.SkipLast(1));

            Assert.Empty(CompareSyntheticNativeAbPlan(baseline.Plan, candidate.Plan));
            Assert.NotEmpty(CompareSyntheticNativeAbPlan(baseline.Plan, changed));
            _ = Assert.ThrowsAny<XunitException>(() => Assert.Empty(CompareSyntheticNativeAbPlan(baseline.Plan, changed)));
        }
    }

    private static ImmutableArray<PlanDifference> CompareSyntheticNativeAbPlan(CompositionPlan existing, CompositionPlan candidate)
    {
        // Synthetic origin: blank DP and distinct TP patterns exercise staging,
        // relocation and complete pre-combiner bytes. This is not Golden evidence.
        const string syntheticOrigin = "synthetic-native-ab-route-staging";
        CompositionOperation oldProcessor = Assert.Single(existing.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        CompositionOperation newProcessor = Assert.Single(candidate.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ImageInitialization transport = Assert.Single(candidate.Initializations,
            static initial => initial.TargetSpaceId == "ab-combiner-transport");
        Assert.Equal(ImageInitializationKind.Blank, transport.Kind);
        Assert.Equal(0xFF, transport.FillByte);
        CompositionOperation stage = Assert.Single(candidate.OrderedOperations,
            static operation => operation.TargetSpaceId == "ab-combiner-transport");
        Assert.Equal(CompositionOperationKind.CopyRange, stage.Kind);
        Assert.Equal(existing.OutputSpaceId, stage.SourceSpaceId);
        Assert.Equal(new ByteRange(0, candidate.OutputInitialization.Capacity), stage.SourceRange);
        Assert.Equal(stage.SourceRange, stage.TargetRange);
        Assert.True(stage.Sequence < newProcessor.Sequence, syntheticOrigin);
        Assert.All(newProcessor.ExternalProcessorInvocation!.StagedArtifactBindings,
            static artifact => Assert.Equal("ab-combiner-transport", artifact.SourceSpaceId));

        Dictionary<string, byte[]> inputs = existing.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .ToDictionary(static space => space.AddressSpaceId, static space =>
            {
                byte[] bytes = new byte[checked((int)space.Length)];
                bytes.AsSpan().Fill(space.AddressSpaceId == "dp-ab-input" ? (byte)0xFF
                    : space.AddressSpaceId == "tp-a-input" ? (byte)0x11 : (byte)0x22);
                return bytes;
            }, StringComparer.Ordinal);
        CompositionExecutionInput input = new(inputs);
        List<PlanDifference> differences = [];
        foreach (string outputSpace in new[] { existing.OutputSpaceId, oldProcessor.TargetSpaceId })
        {
            CompositionPlan before = new(existing.Initializations, outputSpace, existing.AddressSpaces,
                existing.OrderedOperations.TakeWhile(operation => operation.Sequence < oldProcessor.Sequence));
            CompositionPlan after = new(candidate.Initializations, outputSpace, candidate.AddressSpaces,
                candidate.OrderedOperations.TakeWhile(operation => operation.Sequence < newProcessor.Sequence));
            if (outputSpace == existing.OutputSpaceId)
            {
                CompositionExecutionResult beforeExecution = CompositionEngine.Execute(before, input);
                CompositionExecutionResult afterExecution = CompositionEngine.Execute(after, input);
                Assert.Equal(CompositionExecutionStatus.Succeeded, beforeExecution.Status);
                Assert.Equal(CompositionExecutionStatus.Succeeded, afterExecution.Status);
                AssertNativeAbBytes(beforeExecution.OutputBytes, afterExecution.OutputBytes);
            }
            else
            {
                differences.AddRange(CompareNeutralExecution(before, after, input));
            }
        }
        // Preserve every processor fact and every write-back operation. The only
        // renamed source is the independently byte-compared FF transport image.
        ImmutableArray<NeutralOperation> suffix = [.. NeutralPlanComparison.Project([.. candidate.OrderedOperations
            .Where(operation => operation.Sequence >= newProcessor.Sequence)]).Select(static operation => operation with
            {
                ContractValues = [.. operation.ContractValues.Select(static value => value.Value == "ab-combiner-transport"
                    ? value with { Value = CompositionAddressSpaceIds.OutputImage } : value)],
            })];
        differences.AddRange(NeutralPlanComparison.Compare(NeutralPlanComparison.Project([.. existing.OrderedOperations
            .Where(operation => operation.Sequence >= oldProcessor.Sequence)]), suffix));
        return [.. differences];
    }

    private void AssertDeclaredNativeAbPlan(IcRuleSelection selection, CompositionPlan baseline, CompiledComposition actual)
    {
        // The null-input public default is Normal DP even when discovery started
        // from the Dummy DP declaration.
        selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(products.Catalog,
            selection.Ic.IcIds[0], selection.Binding.Id,
            selection.Facts.SetItem("dp-ab-input", IcFactValue.Boolean(true)))).Value;
        IcRuleCompileRequest request = AbEnvelopeRequest(products.Catalog, selection,
            checked((int)selection.Layout.Size.Length!.Value));
        IcCompiledRulePlan declared = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(products.Catalog, selection, request)).Value;
        Assert.Empty(CompareSyntheticNativeAbPlan(baseline, declared.Plan));
        Assert.Empty(NeutralPlanComparison.Compare(declared.Plan, actual.Plan));
        AssertDeclaredNativeAbContracts(selection, declared, request, actual);
    }
}
