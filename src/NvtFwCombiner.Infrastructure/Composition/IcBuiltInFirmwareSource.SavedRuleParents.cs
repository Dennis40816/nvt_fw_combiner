// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>
        ReadGeneralMergeSavedRuleParents()
    {
        if (Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused rejected)
        {
            return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Refused(rejected.Refusal);
        }

        ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>.Builder parents =
            ImmutableDictionary.CreateBuilder<string, SavedRuleV2GeneralMergeAdmissionContext>(StringComparer.Ordinal);
        foreach (CanonicalCapabilityPolicyRoute policy in Policy.Routes.Where(static route =>
            route.Identity.WorkflowId == ExperienceIds.GeneralMerge))
        {
            IcPublishedRoute[] rows = [.. Catalog.Require().PublishedRoutes.Where(candidate => candidate.RouteId == policy.Identity.RouteId)];
            if (rows is not [IcPublishedRoute row] || row.Profiles is not [IcPublishedProfile profile] ||
                profile.Promotion.Stage != SavedRuleSchemaTokens.PromotionStageExecutableCandidate ||
                row.Publication.Selections is not [IcCatalogSelectionDeclaration declaration] ||
                row.DynamicPublication?.LogicalFamilyId is not { Length: > 0 } family)
            {
                return Missing<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>("SavedRule.GeneralMerge.ParentDeclaration");
            }

            BuiltInFirmwareSourceResult<IcRuleSelection> selected = _compilation.SelectDynamicDeclaration(
                policy.Identity, declaration, declaration.Facts);
            if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Refused(refused.Refusal);
            }

            IcRuleSelection selection = selected.Require();
            if (selection.Contract is not { } contract || selection.Plan.Kind != ExperienceIds.GeneralMerge ||
                !selection.Plan.Pre.IsEmpty || !selection.Plan.Steps.IsEmpty || !selection.Plan.Post.IsEmpty)
            {
                return Missing<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>("SavedRule.GeneralMerge.ParentContract");
            }

            // UnitH3 excludes catalog publications. O4 therefore requires the existing whole-tree H3.
            BuiltInIcTreeCapture capture = Capture.Capture!;
            string digest = capture.Identity.TreeDigest;
            string version = capture.Identity.SchemaVersion.ToString(CultureInfo.InvariantCulture) + ".0.0";
            SavedRuleV2ParentBinding parent = new("ic-files-" + policy.Identity.IcId.ToLowerInvariant(),
                version, digest, profile.ProfileId, profile.ProfileVersion, digest,
                family, version, digest, GeneralMergeIds.LogicalOutputMapId);
            parents.Add(policy.Identity.IcId, new SavedRuleV2GeneralMergeAdmissionContext(parent,
                profile.Promotion.Stage,
                [.. contract.Inputs.Select(SavedRuleV2ParentInputPolicy.FromSlot)], [], []));
        }

        return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Available(parents.ToImmutable());
    }
}
