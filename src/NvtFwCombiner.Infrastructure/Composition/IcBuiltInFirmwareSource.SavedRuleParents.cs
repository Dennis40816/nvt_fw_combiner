// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed record GeneralMergeParent(string ProfileId);

internal sealed partial class IcBuiltInFirmwareSource
{
    private const string PromotionStageExecutableCandidate = "executable-candidate";

    internal BuiltInFirmwareSourceResult<ImmutableDictionary<string, GeneralMergeParent>>
        ReadGeneralMergeSavedRuleParents()
    {
        if (Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused rejected)
        {
            return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, GeneralMergeParent>>.Refused(rejected.Refusal);
        }

        ImmutableDictionary<string, GeneralMergeParent>.Builder parents =
            ImmutableDictionary.CreateBuilder<string, GeneralMergeParent>(StringComparer.Ordinal);
        foreach (CanonicalCapabilityPolicyRoute policy in Policy.Routes.Where(static route =>
            route.Identity.WorkflowId == ExperienceIds.GeneralMerge))
        {
            if (Publication.FindDynamicPublication(policy.Identity) is not { } published ||
                published.Route.Profiles is not [IcPublishedProfile profile] ||
                profile.Promotion.Stage != PromotionStageExecutableCandidate ||
                published.Facts.Selections is not [IcCatalogSelectedFacts selected] ||
                published.Route.DynamicPublication is not IcLogicalPublication { FamilyId.Length: > 0 })
            {
                return Missing<ImmutableDictionary<string, GeneralMergeParent>>("SavedRule.GeneralMerge.ParentDeclaration");
            }

            if (Publication.ValidateDeclaredAssociation() is { } refusal)
            {
                return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, GeneralMergeParent>>.Refused(refusal);
            }

            IcRuleSelection selection = selected.Selection;
            if (selection.Contract is null || !selection.Plan.Traits.IsLogical ||
                !selection.Plan.Pre.IsEmpty || !selection.Plan.Steps.IsEmpty || !selection.Plan.Post.IsEmpty)
            {
                return Missing<ImmutableDictionary<string, GeneralMergeParent>>("SavedRule.GeneralMerge.ParentContract");
            }

            parents.Add(policy.Identity.IcId, new GeneralMergeParent(profile.ProfileId));
        }

        return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, GeneralMergeParent>>.Available(parents.ToImmutable());
    }
}
