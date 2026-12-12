using System.Text.Json;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class SavedRuleV2GeneralMergeDraftLoader
{
    internal static SavedRuleV2InspectionResult LoadGeneralReplace(
        JsonElement root,
        SavedRuleV2GeneralReplaceAdmissionContext admissionContext)
    {
        ArgumentNullException.ThrowIfNull(admissionContext);
        SavedCompositionRuleV2AdmissionResult admission =
            SavedCompositionRuleV2Admission.ValidateGeneralReplace(
                root,
                admissionContext);
        return admission.IsValid
            ? ProjectMappings(root, admissionContext.TargetRegions, admission.ParentBinding!)
            : Failed(admission.Issues);
    }
}
