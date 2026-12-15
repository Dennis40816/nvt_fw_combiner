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

    internal static bool TryAuthorizeProcessorWrite(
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
                $"Operation '{operationId}' cannot use source-only view '{targetViewId}' as a processor target.",
                operationId));
            return false;
        }

        ResolvedRegionAccessRule[] applicableRules =
        [
            .. regionAccess.Rules.Values.Where(rule => rule.Region.Range.Contains(target.Range)),
        ];
        if (target.GoverningRegionChain.Count == 0 ||
            applicableRules.Length == 0)
        {
            AddAccessDenied(
                issues,
                operationId,
                $"processor target view '{targetViewId}' has no declared physical profile region");
            return false;
        }

        bool isAuthorableTpCtrlRam = target.GoverningRegionChain[^1] is
        {
            Owner: FirmwareRegionOwner.Tp,
            Kind: FirmwareRegionKind.CtrlRam,
        };
        RegionAccessKind mostSpecificAccess = applicableRules
            .OrderBy(static rule => rule.Region.Range.Length)
            .ThenBy(static rule => rule.Region.RegionId, StringComparer.Ordinal)
            .First()
            .Requirement.Access;
        if (!isAuthorableTpCtrlRam &&
            mostSpecificAccess is not (RegionAccessKind.Hidden or RegionAccessKind.ReadOnly))
        {
            AddAccessDenied(
                issues,
                operationId,
                $"processor target view '{targetViewId}' must be hidden or read-only outside TP CtrlRAM");
            return false;
        }

        foreach (FirmwareRegion region in target.GoverningRegionChain)
        {
            if (!CompiledRegionAccessContract.AllowsPhysicalTarget(region, target.Range, regionAccess.RegionsById))
            {
                AddAccessDenied(
                    issues,
                    operationId,
                    $"physical write constraint '{region.WriteConstraint}' for processor region '{region.RegionId}' does not authorize its target range");
                return false;
            }
        }

        return true;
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
}

internal sealed record ResolvedView(
    string SpaceId,
    ByteRange Range,
    IReadOnlyList<FirmwareRegion> GoverningRegionChain,
    bool IsSourceOnly);

internal sealed record ResolvedRegionAccessRule(
    FirmwareRegion Region,
    CompiledRegionAccessRequirement Requirement);

internal sealed record LoweredRegionAccess(
    CompiledRegionAccessContract Contract,
    IReadOnlyDictionary<string, ResolvedRegionAccessRule> Rules,
    IReadOnlyDictionary<string, FirmwareRegion> RegionsById);
