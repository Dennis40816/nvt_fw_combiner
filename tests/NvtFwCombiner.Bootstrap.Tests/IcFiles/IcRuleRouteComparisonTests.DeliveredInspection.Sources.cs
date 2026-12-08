// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks complete delivered metadata and publication shapes against their source owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private MetadataPlanSourceIdentity? AssertInspectionMetadataSource(ResolvedCapability capability)
    {
        MetadataPlanDefinition metadata = capability.MetadataPlan.Definition;
        if (capability.Identity.WorkflowId != ExperienceIds.CtrlRamReplace)
        {
            return Assert.IsType<MetadataPlanSourceIdentity>(metadata.SourceIdentity);
        }

        MetadataPlanDefinition declared;
        if (capability.CompilationContract.CompilerSemanticId == CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId)
        {
            // The bank adapter binds no metadata argument; BindCompilation owns the empty default.
            Assert.NotNull(products.FindBankDefinition(capability.Identity.RouteId));
            declared = MetadataPlanDefinition.Empty;
        }
        else
        {
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(
                products.FindCtrlRamDefinition(capability.Identity));
            IBuiltInFirmwareSource source = capability.CompiledComposition.V2Details.Provenance.IcIdentity is null
                ? new V2BuiltInFirmwareSource() : products.DynamicSource;
            TopologySelection topology = Assert.IsType<TopologySelection>(
                capability.CompiledComposition.V2Details.Provenance.PhysicalContext.TopologySelection);
            LegacyCombinerPostbuildCommandPlan command = source.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
                .Require().ResolvePlan(definition.Selector, topology.ChipCount);
            BuiltInCtrlRamRoute route = source.ReadCtrlRamRoute(command,
                capability.CompiledComposition.Plan.OutputInitialization.Capacity).Require();
            Assert.Equal(capability.Identity, route.Identity);
            declared = route.ReportMetadataPlan;
        }
        AssertSourceOwnedInspectionMetadata(declared, metadata);
        return metadata.SourceIdentity;
    }

    private static void AssertSourceOwnedInspectionMetadata(MetadataPlanDefinition declared, MetadataPlanDefinition actual)
    {
        Assert.Empty(IcContractStructuralComparer.AllDifferences(declared, actual, "Inspection.Metadata.Source"));
    }

    private void AssertInspectionCompilationContracts(CapabilityRouteIdentity identity,
        CanonicalCapabilityCompilationContract baseline, CanonicalCapabilityCompilationContract actual)
    {
        if (identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            // Hashes, tree bindings and bank tuples belong to their own declaration, including every field.
            Assert.Empty(IcContractStructuralComparer.AllDifferences(
                products.LoadDynamicPublication(identity).CompilationContract, baseline, "Inspection.CompilationContract.V2"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(
                products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract, actual, "Inspection.CompilationContract.IC"));
            AssertInspectionContractParity(identity, baseline, actual);
            return;
        }

        string[] semanticBindings = [.. baseline.SemanticBindingIds];
        string[] offered = [.. baseline.OfferedSelectionGroupMemberSlotIds];
        PlanDifference[] pins = ExpectedLdcDifferences("Publication|" + identity.RouteId);
        if (pins.Length != 0)
        {
            PlanDifference pin = Assert.Single(pins);
            Assert.Equal("Publication.SemanticBindingIds.ICOnly", pin.Path);
            Assert.Equal(string.Empty, pin.Expected);
            string binding = Assert.IsType<string>(pin.Actual);
            Assert.DoesNotContain(binding, baseline.SemanticBindingIds);
            semanticBindings = [.. semanticBindings, binding];
            // ADR 0090 offers the optional Standard input; AB keeps its declaration closed.
            offered = identity.WorkflowId == ExperienceIds.StandardMerge ? [.. offered, binding] : offered;
        }
        CanonicalCapabilityCompilationContract normalized = new(baseline.ProfileId, baseline.ProfileVersion,
            actual.TrustedDefinitionSha256, baseline.AllowedMapVariantIds, baseline.CompilerSemanticId,
            semanticBindings, baseline.AllowsLogicalOutput, baseline.DeclaredLogicalFamilyId,
            semanticBindings.Except(offered, StringComparer.Ordinal))
        {
            IcSourceTree = actual.IcSourceTree,
        };
        Assert.Empty(IcContractStructuralComparer.AllDifferences(normalized, actual, "Inspection.CompilationContract"));
    }
}
