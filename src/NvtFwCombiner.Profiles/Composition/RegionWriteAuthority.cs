// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.Composition;

internal static class RegionWriteAuthority
{
    internal const string InvalidView = "profile.v2.plan.invalid-view";
    private const string RegionAccessDenied = "profile.v2.plan.region-access-denied";

    internal static bool TryAuthorizeTargetWrite(
        string operationId,
        string targetViewId,
        ResolvedView target,
        LoweredRegionAccess regionAccess,
        List<CompositionIssue> issues)
    {
        if (target.IsSourceOnly)
        {
            issues.Add(new CompositionIssue(
                InvalidView,
                $"Operation '{operationId}' cannot use source-only view '{targetViewId}' as a target.",
                operationId));
            return false;
        }

        if (target.GoverningRegionChain.Count == 0)
        {
            return true;
        }

        CompiledReadOnlyRange? restriction = regionAccess.Contract.GetTargetWriteRestriction(
            target.Range, target.SpaceId, regionAccess.RegionsById);
        if (restriction is null)
        {
            return true;
        }
        string detail = restriction.ReasonKind switch
        {
            CompiledReadOnlyReasonKind.NoAccessRule =>
                $"target view '{targetViewId}' has no declared profile access rule",
            CompiledReadOnlyReasonKind.ProfileAccess =>
                $"profile access '{restriction.AccessRule!.Access}' for region '{restriction.GoverningRegion.RegionId}' does not authorize its target range",
            CompiledReadOnlyReasonKind.PhysicalWriteConstraint =>
                $"physical write constraint '{restriction.GoverningRegion.WriteConstraint}' for region '{restriction.GoverningRegion.RegionId}' does not authorize its target range",
            _ => throw new InvalidOperationException("Unknown compiled authoring restriction."),
        };
        AddAccessDenied(issues, operationId, detail);
        return false;
    }

    internal static void AddAccessDenied(
        List<CompositionIssue> issues,
        string operationId,
        string detail)
    {
        issues.Add(new CompositionIssue(
            RegionAccessDenied,
            $"Operation '{operationId}' {detail}.",
            operationId));
    }

    internal static CompositionIssue? ViewRangeIssue(string viewId, AddressSpace space, ByteRange range)
    {
        return space.Contains(range) ? null : new CompositionIssue(RegionWriteAuthority.InvalidView,
            $"View '{viewId}' escapes address space '{space.AddressSpaceId}'.", viewId);
    }
}

internal sealed record ResolvedView(
    string SpaceId,
    ByteRange Range,
    IReadOnlyList<FirmwareRegion> GoverningRegionChain,
    bool IsSourceOnly);

internal sealed record LoweredRegionAccess(
    CompiledRegionAccessContract Contract,
    IReadOnlyDictionary<string, FirmwareRegion> RegionsById);
