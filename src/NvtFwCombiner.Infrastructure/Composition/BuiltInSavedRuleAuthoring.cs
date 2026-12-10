using NvtFwCombiner.Application.Authoring;
namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed class BuiltInSavedRuleAuthoring(IBuiltInFirmwareSource firmwareSource) : ISavedRuleAuthoring
{
    public SavedRuleV2DraftLoadResult<GeneralMergeDraftState> LoadGeneralMergeSavedRule(
        string icId,
        string path,
        IReadOnlyDictionary<string, string> slotsById)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return firmwareSource is IcBuiltInFirmwareSource ic
            ? LoadWithIcFileParent(ic, icId, path, slotsById)
            : BuiltInV2RegistrationRegistry.GeneralMergeByIc.TryGetValue(
                icId,
                out GeneralMergeV2CandidateRegistration? registration)
                ? SavedRuleV2GeneralMergeDraftLoader.Load(
                    path,
                    slotsById,
                    registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext(
                        registration.ProfileId))
                : GeneralMergeParentUnavailable(icId);
    }

    private static SavedRuleV2DraftLoadResult<GeneralMergeDraftState> LoadWithIcFileParent(
        IcBuiltInFirmwareSource ic,
        string icId,
        string path,
        IReadOnlyDictionary<string, string> slotsById)
    {
        return ic.ReadGeneralMergeParent(icId) is
            BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Available available
            ? SavedRuleV2GeneralMergeDraftLoader.Load(path, slotsById, available.Value)
            : GeneralMergeParentUnavailable(icId);
    }

    private static SavedRuleV2DraftLoadResult<GeneralMergeDraftState> GeneralMergeParentUnavailable(string icId)
    {
        return SavedRuleLoadFailure<GeneralMergeDraftState>(
            $"No exact trusted {icId} / General Merge parent is registered.");
    }

    public string? GetGeneralReplaceSavedRuleReferenceSlotId(string icId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return BuiltInV2RegistrationRegistry.GeneralReplaceByIc.TryGetValue(
                icId,
                out GeneralReplaceV2Registration? registration)
            ? registration.ReferenceSlotId
            : null;
    }

    public SavedRuleV2DraftLoadResult<GeneralMappingDraftState> LoadGeneralReplaceSavedRule(
        string icId,
        string path,
        IReadOnlyDictionary<string, string> slotsById)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return BuiltInV2RegistrationRegistry.GeneralReplaceByIc.TryGetValue(
                icId,
                out GeneralReplaceV2Registration? registration)
            ? SavedRuleV2GeneralMergeDraftLoader.LoadGeneralReplace(
                path,
                slotsById,
                registration.SavedRuleAdmissionContext)
            : SavedRuleLoadFailure<GeneralMappingDraftState>(
                $"No exact trusted {icId} / General Replace Saved Rule parent is registered.");
    }

    public SavedRuleV2InspectionResult InspectSavedRuleV2(string path)
    {
        return SavedRuleV2Inspector.Inspect(path, firmwareSource as IcBuiltInFirmwareSource);
    }

    private static SavedRuleV2DraftLoadResult<TDraft> SavedRuleLoadFailure<TDraft>(
        string message)
        where TDraft : class
    {
        return new SavedRuleV2DraftLoadResult<TDraft>(
            null,
            null,
            null,
            null,
            [new SavedRuleValidationIssue(
                SavedRuleIssueCodes.ParentUnavailable,
                message,
                "$.parent")]);
    }
}
