using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    private static SavedRuleV2DraftLoadResult<GeneralMappingDraftState> LoadGeneralReplaceRule(
        string rulePath,
        string referencePath,
        string? sourcePath)
    {
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [BuiltInV2RegistrationRegistry.GeneralReplaceByIc["NT51926"].ReferenceSlotId] =
                referencePath,
        };
        if (sourcePath is not null)
        {
            bindings["source-bin"] = sourcePath;
        }

        return SavedRuleV2GeneralMergeDraftLoader.LoadGeneralReplace(
            rulePath,
            bindings,
            BuiltInV2RegistrationRegistry.GeneralReplaceByIc["NT51926"]
                .SavedRuleAdmissionContext);
    }
}
