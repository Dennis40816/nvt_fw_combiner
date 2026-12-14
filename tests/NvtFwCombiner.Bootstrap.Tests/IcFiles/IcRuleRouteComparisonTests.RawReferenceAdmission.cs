// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares raw reference requests at the public and published-binding boundaries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Raw bindings cannot disappear or gain authority before the V2 admission owner sees them.</summary>
        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, false)]
        [InlineData(3, false)]
        [InlineData(4, false)]
        [InlineData(5, false)]
        [InlineData(6, false)]
        [InlineData(7, false)]
        [InlineData(8, false)]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(2, true)]
        [InlineData(3, true)]
        [InlineData(4, true)]
        [InlineData(5, true)]
        [InlineData(6, true)]
        [InlineData(7, true)]
        [InlineData(8, true)]
        public void RawRuntimeReferenceBindingsRetainCompleteV2Issues(int counterexample, bool cascade)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceRangeBoundary(3, 3, request => ChangeRawReferenceRequest(request, counterexample), cascade);

            Assert.False(expected.IsCompiled);
            Assert.NotEmpty(expected.Issues);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Binding.Issues"));
        }

        /// <summary>Source and target failures retain the complete mapping-stage report and shape-first behavior.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void RuntimeReferenceMultipleRangeIssuesRetainV2Stages(bool callerRegion, bool cascade)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceRangeBoundary(3, 4, request => request with
                {
                    Mappings = [ReferenceAdmissionMapping(request.Mappings[0],
                        targetStart: request.Inputs[0].Length - 1, targetRegionId: callerRegion ? "caller-region" : null)],
                }, cascade);

            Assert.False(expected.IsCompiled);
            Assert.NotEmpty(expected.Issues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Binding.Issues"));
        }

        /// <summary>Diagnostic and exact-publication wrappers preserve the full typed binding refusal.</summary>
        [Fact]
        public void RuntimeReferenceTypedIssuesSurviveSourceWrappers()
        {
            (V2CompositionPlanCompileResult expected, _, _) = Comparison.CompileReferenceRangeBoundary(2147483648L, 3);
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            (IcPublishedRoute row, _, IcRuleCompileRequest seed) = Comparison.PinnedReferenceRequest(source, identity);
            IcRuleCompileRequest request = seed with
            {
                Inputs = [seed.Inputs[0], seed.Inputs[1] with { Length = 2147483648L }],
            };

            BuiltInFirmwareSourceResult<IcCompiledRulePlan> diagnostic = source.Compilation.CompileRuntimePlan(identity, row.Publication.Selections[0], request);
            BuiltInFirmwareSourceResult<IcPublishedPlanBinding> published = source.CompilePublishedPlanBinding(identity, row.Publication.Selections[0], request);

            Assert.False(expected.IsCompiled);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<IcCompiledRulePlan>.Refused>(diagnostic);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused>(published);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, diagnostic.GetIssues(), "Diagnostic.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, published.GetIssues(), "Published.Issues"));
        }

        /// <summary>Reference metadata preparation retains precedence over later binding admission.</summary>
        [Theory]
        [InlineData(true, FirmwareMapResolutionStatus.Rejected, FirmwareMapResolutionRejectionKind.NoMatchingMap)]
        [InlineData(false, FirmwareMapResolutionStatus.Pending, null)]
        public void InvalidReferenceMetadataRetainsCompleteV2PreparationIssues(bool includeCapture,
            FirmwareMapResolutionStatus status, FirmwareMapResolutionRejectionKind? rejectionKind)
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) = Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
            FirmwareArtifactPayload[] captures = includeCapture
                ? [new FirmwareArtifactPayload("reference-base", new byte[checked((int)seed.Inputs[0].Length)])] : [];
            V2RuntimeReferenceReplaceCompileRequest request = new(
                [.. seed.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                    new V2ExplicitMappingInputBinding("unexpected", "unexpected", 3)], seed.Mappings,
                processorProtocolPlan: Assert.Single(seed.Processors.Values).Protocol);
            TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);
            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> physical =
                compiler.ReadDynamicPhysicalFacts(identity, selection, captures, topology, out FirmwareMapResolutionResult? mapResolution);

            V2CompositionPlanCompileResult expected = bundle.CompileRuntimeReferenceReplace(definition.Route.ProfileId,
                definition.Route.ProfileVersion, identity.IcId, identity.WorkflowId, topology, captures, request);
            BuiltInFirmwareSourceResult<CompiledComposition> actual = Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(
                identity, row.Publication.Selections[0], captures, request, topology);

            BuiltInFirmwareSourceRefusal physicalRefusal = Assert.IsType<
                BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused>(physical).Refusal;
            FirmwareMapResolutionResult resolution = Assert.IsType<FirmwareMapResolutionResult>(mapResolution);
            Assert.Equal(status, resolution.Status);
            Assert.Equal(rejectionKind, resolution.RejectionKind);
            Assert.Empty(physicalRefusal.CompilationIssues);
            Assert.False(expected.IsCompiled);
            Assert.NotEmpty(expected.Issues);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Preparation.Issues"));
        }
    }

    private static IcRuleCompileRequest ChangeRawReferenceRequest(IcRuleCompileRequest request, int counterexample)
    {
        return counterexample switch
        {
            0 => request with { Inputs = [.. request.Inputs, new IcResolvedInput("unexpected", "unexpected", 3)] },
            1 => request with { Inputs = [.. request.Inputs, new IcResolvedInput("reference-base", "unexpected", 3)] },
            2 => request with { Inputs = [.. request.Inputs, request.Inputs[1]] },
            3 => request with { Inputs = [.. request.Inputs, new IcResolvedInput("unused", "ctrlram-source", 3)] },
            4 => request with
            {
                Inputs = [.. request.Inputs, new IcResolvedInput("unused", "ctrlram-source", 3)],
                Mappings = [ReferenceAdmissionMapping(request.Mappings[0], sequence: int.MaxValue)],
            },
            5 => request with { Inputs = [request.Inputs[0], null!] },
            6 => request with { Mappings = [null!] },
            7 => request with { Inputs = [request.Inputs[0], request.Inputs[1] with { SlotId = "source" }] },
            8 => request with { Inputs = [request.Inputs[0], request.Inputs[1] with { Length = 0 }] },
            _ => throw new ArgumentOutOfRangeException(nameof(counterexample)),
        };
    }

    private static ExplicitMapping ReferenceAdmissionMapping(ExplicitMapping mapping, long? targetStart = null,
        string? targetRegionId = null, int? sequence = null)
    {
        return new ExplicitMapping(mapping.MappingId, sequence ?? mapping.Sequence, mapping.OperationKind,
            mapping.SourceBindingId, mapping.SourceRange, mapping.TargetSpaceId,
            new ByteRange(targetStart ?? mapping.TargetRange.Start, mapping.TargetRange.Length), mapping.OverlapPolicy,
            mapping.Alignment, mapping.Reason, targetRegionId: targetRegionId);
    }
}
