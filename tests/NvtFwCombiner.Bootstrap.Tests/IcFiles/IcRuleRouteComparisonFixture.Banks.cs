// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    internal static V2RuntimeReferenceReplacePostbuildPolicy? CreatePlacementPolicy(
        IcExternalInvocation _, LegacyCombinerPostbuildProfile profile, int count,
        TpCtrlRamPostbuildSource? diffSource = null)
    {
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            selector => selector.MatchesReportedChipCount(count));
        return CreatePlacementPolicy(profile.ResolvePlan(selector, count), count, diffSource);
    }

    internal static V2RuntimeReferenceReplacePostbuildPolicy? CreatePlacementPolicy(
        LegacyCombinerPostbuildCommandPlan command, int count, TpCtrlRamPostbuildSource? diffSource = null)
    {
        LegacyCombinerPostbuildProfile profile = command.Profile;
        if (command.Branch != LegacyCombinerPostbuildBranch.Cascade || profile.DiffDlmPolicy is null)
        {
            return null;
        }

        LegacyCombinerDiffDlmPolicy policy = profile.DiffDlmPolicy;
        return new V2RuntimeReferenceReplacePostbuildPolicy(policy.PolicyId,
            diffSource is null ? null : DynamicCtrlRamReplacementIds.Create(diffSource.SourceId),
            diffSource?.Blocks.Select(static block => new ByteRange(block.SourceOffset, block.FirmwareRange.Length)),
            diffSource is null ? null : CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder,
            policy.FirmwareConfigBackupAuthority, policy.GetResolvedFirmwareConfigBackupAuthority(count),
            policy.GetExpectedFirmwareConfigBackupStart(count), policy.FirmwareConfigBackupLength,
            CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid,
            CompositionPlanningIssueCodes.ReplaceCtrlRamDynamicDiffDlmInactiveMutation,
            CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementUnexpected);
    }

}
