using NvtFwCombiner.Application.Authoring;
namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed class BuiltInSavedRuleAuthoring(IBuiltInFirmwareSource firmwareSource) : ISavedRuleAuthoring
{
    public SavedRuleV2InspectionResult InspectSavedRuleV2(string path)
    {
        return SavedRuleV2Inspector.Inspect(path, firmwareSource as IcBuiltInFirmwareSource);
    }
}
