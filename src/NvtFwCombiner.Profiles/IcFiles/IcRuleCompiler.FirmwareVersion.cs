// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private static V2CompositionPlanCompiler.RuntimeFirmwareVersionEditLowering LowerFirmwareVersionEdit(
        IcRuleSelection selection, IcRuleCompileRequest request)
    {
        if (request.FirmwareVersionEdit is null)
        {
            return V2CompositionPlanCompiler.RuntimeFirmwareVersionEditLowering.Empty;
        }

        if (selection.Plan.Kind != ExperienceIds.CtrlRamReplace || !selection.Layout.Banks.IsEmpty ||
            request.FirmwareVersionMap is not { } map || selection.Plan.Initial.Input is not { } referenceSlotId)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark,
                "profile.v2.runtime-reference-replace.firmware-version-edit-invalid"));
        }

        List<CompositionIssue> issues = [];
        V2CompositionPlanCompiler.RuntimeFirmwareVersionEditLowering lowered = V2CompositionPlanCompiler.LowerRuntimeFirmwareVersionEdit(
            CompositionAddressSpaceIds.OutputImage, referenceSlotId, map,
            selection.Plan.UserMappings.Any(mapping => selection.Layout.Inputs[mapping.Input].TooLong == "truncate-warning"),
            selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post).Any(step =>
                step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark)),
            request.FirmwareVersionEdit,
            map.ImageMap.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal), issues);
        return issues.Count == 0 ? lowered : throw new IcBindingException(new IcFileError(
            IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, issues[0].Code));
    }
}
