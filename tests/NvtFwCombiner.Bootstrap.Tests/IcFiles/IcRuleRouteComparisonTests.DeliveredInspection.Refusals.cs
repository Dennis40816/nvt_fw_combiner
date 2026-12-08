// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares refused inspection declarations through their source-owned status projection.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static void AssertInspectionRefusalEqual(FirmwareInspectionSnapshot expected, FirmwareInspectionSnapshot actual,
        AuthoringCapabilityCatalogSnapshot leftCatalog, AuthoringCapabilityCatalogSnapshot rightCatalog,
        AuthoringCapabilityRoute leftRoute, AuthoringCapabilityRoute rightRoute,
        CompositionHostServices v2, CompositionHostServices current, string? abMetadataState)
    {
        ResolvedCapabilityRoute left = AssertInspectionDeclarationSource(leftCatalog, leftRoute, v2);
        ResolvedCapabilityRoute right = AssertInspectionDeclarationSource(rightCatalog, rightRoute, current);
        AuthoringInputSlotStatus leftStatus = Assert.IsType<AuthoringInputSlotStatus>(expected.InputSlotStatus);
        AuthoringInputSlotStatus rightStatus = Assert.IsType<AuthoringInputSlotStatus>(actual.InputSlotStatus);
        AssertInspectionStatusSource(leftStatus, leftRoute, leftCatalog.ResolutionToken);
        AssertInspectionStatusSource(rightStatus, rightRoute, rightCatalog.ResolutionToken);
        CompositionIssue primary = expected.AuthoringCompilationIssues[0];
        PlanDifference[] sourceDifferences = ExpectedAbMetadataRefusalDifferences(abMetadataState, leftStatus, "Inspection.Refusal.Source");
        if (sourceDifferences.Length != 0)
        {
            CompositionIssue ownIssue = Assert.Single(expected.AuthoringCompilationIssues,
                issue => issue.OperationId == leftStatus.AddressSpaceId);
            Assert.Equal(CompiledInputArtifactInspectionFinding.FromIssue(ownIssue, leftStatus.SlotId, leftStatus.AddressSpaceId),
                Assert.Single(leftStatus.InspectionFindings));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(leftStatus.InspectionFindings,
                rightStatus.InspectionFindings, "Inspection.Refusal.Findings"));
        }
        Assert.Equal(sourceDifferences, IcContractStructuralComparer.AllDifferences(
            ProjectInspectionRefusal(leftStatus, left, primary), leftStatus, "Inspection.Refusal.Source"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new { leftStatus.CapturedSource, leftStatus.ConfigurationBlocker },
            new { rightStatus.CapturedSource, rightStatus.ConfigurationBlocker }, "Inspection.Refusal.Capture"));
        Assert.Equal(ExpectedAbMetadataRefusalDifferences(abMetadataState, leftStatus, "Inspection.Refusal.Status"),
            IcContractStructuralComparer.AllDifferences(
                ProjectInspectionRefusal(leftStatus, right, primary), rightStatus, "Inspection.Refusal.Status"));
    }

    private static PlanDifference[] ExpectedAbMetadataRefusalDifferences(string? state, AuthoringInputSlotStatus status, string path)
    {
        if (state != "malformed" || status.WorkflowId != ExperienceIds.AbMerge ||
            status.SlotId is not (CompositionAddressSpaceIds.TpAInput or CompositionAddressSpaceIds.TpBInput))
        {
            return [];
        }
        // Source-location publication retains one unreadable-Backup finding per TP slot.
        // The slot's own issue supplies its readiness reason; the batch still retains A-first issue order.
        const string unreadable = ": IC Count is unreadable; no unambiguous valid canonical NVT FWConfig Backup.";
        PlanDifference finding = new(path + ".InspectionFindings.Count", "0", "1");
        return status.SlotId == CompositionAddressSpaceIds.TpBInput
            ? [finding, new PlanDifference(path + ".SelectionReadiness.Reason", "tp-a-input" + unreadable, "tp-b-input" + unreadable)]
            : [finding];
    }

    private static ResolvedCapabilityRoute AssertInspectionDeclarationSource(AuthoringCapabilityCatalogSnapshot catalog,
        AuthoringCapabilityRoute route, CompositionHostServices host)
    {
        Assert.Null(route.ExactCapability);
        Assert.Null(route.CompilationFingerprint);
        Assert.False(route.ExecutionAdmitted);
        CapabilityRouteResolutionResult resolution = host.Catalog.ResolveDynamicRoute(route.Identity.RouteId);
        Assert.Null(resolution.Issue);
        ResolvedCapabilityRoute declaration = Assert.IsType<ResolvedCapabilityRoute>(resolution.Route);
        Assert.Equal(catalog.ResolutionToken, declaration.ResolutionToken);
        Assert.Equal(declaration.Identity, route.Identity);
        Assert.Equal(declaration.CapabilityFingerprint, route.CapabilityFingerprint);
        return declaration;
    }

    private static AuthoringInputSlotStatus ProjectInspectionRefusal(AuthoringInputSlotStatus status,
        ResolvedCapabilityRoute declaration, CompositionIssue primary)
    {
        return AuthoringInputSlotInspectionService.BlockBeforeCompilation(declaration, status.AuthoringRevision,
            status.SlotId, status.AddressSpaceId, primary.Code, primary.Message, status.FileStamp,
            Assert.IsType<string>(status.SelectedPathHint), status.CapturedSource, status.ConfigurationBlocker);
    }
}
