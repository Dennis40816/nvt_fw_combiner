// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares refused inspection declarations through their source-owned status projection.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static void AssertInspectionRefusalEqual(FirmwareInspectionSnapshot expected, FirmwareInspectionSnapshot actual,
        AuthoringCapabilityCatalogSnapshot leftCatalog, AuthoringCapabilityCatalogSnapshot rightCatalog,
        AuthoringCapabilityRoute leftRoute, AuthoringCapabilityRoute rightRoute,
        CompositionHostServices v2, CompositionHostServices current)
    {
        ResolvedCapabilityRoute left = AssertInspectionDeclarationSource(leftCatalog, leftRoute, v2);
        ResolvedCapabilityRoute right = AssertInspectionDeclarationSource(rightCatalog, rightRoute, current);
        AuthoringInputSlotStatus leftStatus = Assert.IsType<AuthoringInputSlotStatus>(expected.InputSlotStatus);
        AuthoringInputSlotStatus rightStatus = Assert.IsType<AuthoringInputSlotStatus>(actual.InputSlotStatus);
        AssertInspectionStatusSource(leftStatus, leftRoute, leftCatalog.ResolutionToken);
        AssertInspectionStatusSource(rightStatus, rightRoute, rightCatalog.ResolutionToken);
        CompositionIssue primary = expected.AuthoringCompilationIssues[0];
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            ProjectInspectionRefusal(leftStatus, left, primary), leftStatus, "Inspection.Refusal.Source"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new { leftStatus.CapturedSource, leftStatus.ConfigurationBlocker },
            new { rightStatus.CapturedSource, rightStatus.ConfigurationBlocker }, "Inspection.Refusal.Capture"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            ProjectInspectionRefusal(leftStatus, right, primary), rightStatus, "Inspection.Refusal.Status"));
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
