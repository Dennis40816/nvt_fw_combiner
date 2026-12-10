// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares inspection values while checking each publication against its own source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private void AssertDeliveredInspectionEqual(FirmwareInspectionSnapshot expected, FirmwareInspectionSnapshot actual,
        CompositionHostServices v2, CompositionHostServices current, string? abMetadataState = null)
    {
        // Catalogs carry compiler authority, not just display values. Compare their products through
        // the existing source-aware owner, and keep every other snapshot property in the comparison.
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            expected with { InputSlotCatalog = null, InputSlotStatus = null, CtrlRamBaseInspection = null },
            actual with { InputSlotCatalog = null, InputSlotStatus = null, CtrlRamBaseInspection = null }, "Inspection"));
        AssertCtrlRamBaseInspectionEqual(expected.CtrlRamBaseInspection, actual.CtrlRamBaseInspection, v2, current);
        if (expected.InputSlotCatalog is null)
        {
            Assert.Null(actual.InputSlotCatalog);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.InputSlotStatus, actual.InputSlotStatus,
                "Inspection.InputSlotStatus"));
            return;
        }

        AuthoringCapabilityCatalogSnapshot leftCatalog = expected.InputSlotCatalog;
        AuthoringCapabilityCatalogSnapshot rightCatalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(actual.InputSlotCatalog);
        Assert.Equal(v2.Catalog.GetCurrentSnapshot().ResolutionToken, leftCatalog.ResolutionToken);
        Assert.Equal(current.Catalog.GetCurrentSnapshot().ResolutionToken, rightCatalog.ResolutionToken);
        Assert.Equal(leftCatalog.WorkflowId, rightCatalog.WorkflowId);
        Assert.Equal(leftCatalog.IcChoices, rightCatalog.IcChoices);
        AuthoringCapabilityRoute leftRoute = Assert.Single(leftCatalog.Routes);
        AuthoringCapabilityRoute rightRoute = Assert.Single(rightCatalog.Routes);
        Assert.Equal(leftRoute.Identity, rightRoute.Identity);
        Assert.Equal(leftRoute.ExecutionAdmitted, rightRoute.ExecutionAdmitted);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(leftRoute.SlotDefinitions, rightRoute.SlotDefinitions,
            "Inspection.Catalog.SlotDefinitions"));
        AssertInspectionDiscoveryEqual(leftRoute.DiscoveryTransition, rightRoute.DiscoveryTransition, v2, current);
        if (leftRoute.ExactCapability is null)
        {
            AssertInspectionRefusalEqual(expected, actual, leftCatalog, rightCatalog, leftRoute, rightRoute, v2, current, abMetadataState);
            return;
        }
        ResolvedCapability left = AssertInspectionCapabilitySource(leftCatalog, leftRoute, v2);
        ResolvedCapability right = AssertInspectionCapabilitySource(rightCatalog, rightRoute, current);
        Assert.Null(left.CompiledComposition.V2Details.Provenance.IcIdentity);
        Assert.NotNull(right.CompiledComposition.V2Details.Provenance.IcIdentity);
        Assert.Equal(left.CompiledComposition.Eligibility, right.CompiledComposition.Eligibility);
        List<PlanDifference> differences = PublishedCompositionDifferences(left.Identity,
            CompiledComposition.CreateV2(left.CompiledComposition.Plan, left.CompiledComposition.V2Details),
            CompiledComposition.CreateV2(right.CompiledComposition.Plan, right.CompiledComposition.V2Details));
        string key = left.Identity.WorkflowId == ExperienceIds.CtrlRamReplace
            ? left.Identity.RouteId : MapBoundComparisonKey(left.Identity, right.CompiledComposition);
        Assert.True(MatchesExpectedDifferences(key, [.. differences]), key + " | " + string.Join("; ", differences));
        AssertRouteMetadataEqual(left.Identity, left.MetadataPlan.Definition, right.MetadataPlan.Definition);
        AssertInspectionCapabilityValues(left, right);

        AuthoringInputSlotStatus leftStatus = Assert.IsType<AuthoringInputSlotStatus>(expected.InputSlotStatus);
        AuthoringInputSlotStatus rightStatus = Assert.IsType<AuthoringInputSlotStatus>(actual.InputSlotStatus);
        AssertInspectionStatusSource(leftStatus, leftRoute, leftCatalog.ResolutionToken);
        AssertInspectionStatusSource(rightStatus, rightRoute, rightCatalog.ResolutionToken);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new { leftStatus.CapturedSource, leftStatus.ConfigurationBlocker },
            new { rightStatus.CapturedSource, rightStatus.ConfigurationBlocker }, "Inspection.InputSlotStatus"));
        // Only the exact owner-decided overlay length difference of the named route and slot may remain.
        List<PlanDifference> statusDifferences = IcContractStructuralComparer.AllDifferences(
            leftStatus.RebindEquivalentCapability(right, leftStatus.AuthoringRevision), rightStatus,
            "Inspection.InputSlotStatus");
        string statusKey = InputSlotStatusKey(right.Identity.RouteId, rightStatus.AddressSpaceId);
        Assert.True(MatchesExpectedDifferences(statusKey, [.. statusDifferences]),
            statusKey + " | " + string.Join("; ", statusDifferences));
    }

    // The V2 host publishes the frozen V2 policy, so each resolution token is checked against its own host,
    // like the catalog tokens above. Every other base-inspection value stays in the exact comparison.
    private static void AssertCtrlRamBaseInspectionEqual(CtrlRamBaseInspection? expected, CtrlRamBaseInspection? actual,
        CompositionHostServices v2, CompositionHostServices current)
    {
        Assert.Equal(expected is null, actual is null);
        if (expected is null || actual is null)
        {
            return;
        }
        Assert.Equal(v2.Catalog.GetCurrentSnapshot().ResolutionToken, expected.ResolutionToken);
        Assert.Equal(current.Catalog.GetCurrentSnapshot().ResolutionToken, actual.ResolutionToken);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new
            {
                expected.Kind,
                expected.EffectiveDraft,
                expected.Banks,
                expected.Issues,
                expected.ReferenceStamp,
                expected.StandardEventBufferFormatVersion,
                expected.StandardTpSvn
            },
            new
            {
                actual.Kind,
                actual.EffectiveDraft,
                actual.Banks,
                actual.Issues,
                actual.ReferenceStamp,
                actual.StandardEventBufferFormatVersion,
                actual.StandardTpSvn
            }, "Inspection.CtrlRamBaseInspection"));
    }

    private ResolvedCapability AssertInspectionCapabilitySource(AuthoringCapabilityCatalogSnapshot catalog,
        AuthoringCapabilityRoute route, CompositionHostServices host)
    {
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(route.ExactCapability);
        Assert.Same(capability, host.Catalog.ResolveCurrentCompilation(capability.CompiledComposition, capability));
        Assert.Equal(catalog.ResolutionToken, capability.ResolutionToken);
        Assert.Equal(capability.ResolutionToken, capability.MetadataPlan.ResolutionToken);
        Assert.Equal(capability.Identity, route.Identity);
        Assert.Equal(capability.CapabilityFingerprint, capability.CompiledComposition.CapabilityFingerprint);
        Assert.Equal(capability.CapabilityFingerprint, route.CapabilityFingerprint);
        Assert.Equal(capability.CompiledComposition.CompilationFingerprint, route.CompilationFingerprint);
        Assert.Equal(capability.ExecutionAdmitted, route.ExecutionAdmitted);
        CanonicalCapabilityCompilationContract contract = capability.CompilationContract;
        Assert.Equal(CapabilityDefinitionFingerprint.Compute(capability.Identity, contract.ProfileId, contract.ProfileVersion,
            contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId, contract.SemanticBindingIds),
            capability.CapabilityFingerprint);
        MetadataPlanSourceIdentity? source = AssertInspectionMetadataSource(capability);
        // Runtime-reference report plans retain the declared Standard counterpart, including its bundle.
        // The compilation contract validates that exact relation for V2 and IC sources alike.
        contract.ValidateCompilation(capability.Identity, capability.CompiledComposition,
            capability.MetadataPlan.Definition, capability.RuntimeReferenceProof, capability.MemoryLayoutContext);
        Assert.Equal(capability.CompiledComposition.V2Details.Provenance.IcIdentity?.Tree, contract.IcSourceTree);
        if (source is null)
        {
            return capability;
        }
        if (capability.Identity.WorkflowId != ExperienceIds.CtrlRamReplace)
        {
            Assert.Equal(capability.CompiledComposition.V2Details.Provenance.IcIdentity, source.IcIdentity);
            Assert.Equal(contract.TrustedDefinitionSha256, source.TrustedDefinitionSha256);
        }
        Assert.Equal(source.IcIdentity?.Tree, capability.CompilationContract.IcSourceTree);
        Assert.All(capability.MetadataPlan.Definition.Entries, entry =>
            Assert.Equal(source.IcIdentity, entry.IcContext?.IcIdentity));
        return capability;
    }

    private static void AssertInspectionStatusSource(AuthoringInputSlotStatus status, AuthoringCapabilityRoute route,
        ResolutionToken resolutionToken)
    {
        Assert.Equal(route.Identity.RouteId, status.RouteId);
        Assert.Equal(route.Identity.WorkflowId, status.WorkflowId);
        Assert.Equal(resolutionToken, status.ResolutionToken);
        Assert.Equal(route.CapabilityFingerprint, status.CapabilityFingerprint);
        Assert.Equal(route.CompilationFingerprint, status.CompilationFingerprint);
    }

    private void AssertInspectionCapabilityValues(ResolvedCapability expected, ResolvedCapability actual)
    {
        Assert.Equal(expected.Identity, actual.Identity);
        Assert.Equal(expected.ExecutionAdmitted, actual.ExecutionAdmitted);
        Assert.Equal(BuiltInFirmwareComparisonTestSupport.Rebind(expected.Authoring, actual.CapabilityFingerprint), actual.Authoring);
        Assert.Equal(BuiltInFirmwareComparisonTestSupport.Rebind(expected.Publication, actual.CapabilityFingerprint), actual.Publication);
        Assert.Equal(BuiltInFirmwareComparisonTestSupport.Rebind(expected.Evidence, actual.CapabilityFingerprint), actual.Evidence);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new { expected.RuntimeReferenceProof, expected.GeneralExecutionPlan, expected.CtrlRamExecutionPlan },
            new { actual.RuntimeReferenceProof, actual.GeneralExecutionPlan, actual.CtrlRamExecutionPlan }, "Inspection.Capability"));
        List<PlanDifference> differences = [];
        ComparePublicationMemory(expected.MemoryLayoutContext, actual.MemoryLayoutContext, differences);
        Assert.Empty(differences);
        AssertInspectionCompilationContracts(expected.Identity, expected.CompilationContract, actual.CompilationContract);
        Assert.Equal(expected.MetadataPlan.Entries.Select(static entry => entry.State), actual.MetadataPlan.Entries.Select(static entry => entry.State));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.MetadataPlan.Definition.FullImageContext,
            actual.MetadataPlan.Definition.FullImageContext, "Inspection.Metadata.FullImageContext"));
    }

    private void AssertRouteMetadataEqual(CapabilityRouteIdentity identity,
        MetadataPlanDefinition expectedMetadata, MetadataPlanDefinition actualMetadata)
    {
        Assert.Empty(IcContractStructuralComparer.AllDifferences(IcStaticRoutePublicationTests.MetadataValues(expectedMetadata),
            IcStaticRoutePublicationTests.MetadataValues(actualMetadata), "Metadata.Entries"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedMetadata.ReportProjections, actualMetadata.ReportProjections, "Metadata.ReportProjections"));
        Assert.Equal(expectedMetadata.SourceIdentity?.ProfileId, actualMetadata.SourceIdentity?.ProfileId);
        Assert.Equal(expectedMetadata.SourceIdentity?.ProfileVersion, actualMetadata.SourceIdentity?.ProfileVersion);
        if (expectedMetadata.SourceIdentity is not null)
        {
            Assert.Equal(products.LoadIcUnitHash(identity.IcId), actualMetadata.SourceIdentity?.TrustedDefinitionSha256);
            Assert.NotNull(actualMetadata.SourceIdentity?.IcIdentity);
        }
        Assert.All(expectedMetadata.Entries.Zip(actualMetadata.Entries), static entries =>
            Assert.Empty(IcMetadataStructuralComparer.Differences(
                IcMetadataComparisonFixture.ApplyFixedEndFlagAmendment(entries.First.ImageMap, entries.First.StructureDefinition),
                entries.Second.StructureDefinition)));
    }
}
