using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string ScriptConsentWarning => Get(nameof(ScriptConsentWarning));
    public string RunScriptThisBuild => Get(nameof(RunScriptThisBuild));

    internal string FormatScriptConsentSummary(int running, int total)
    {
        return running == total ? Format("ScriptConsentSummary", total)
            : running == 0 ? Get("ScriptConsentNone") : Format("ScriptConsentPartial", running, total);
    }

    internal string FormatScriptOutputLengthWarning(long mappingLength, long outputLength)
    {
        return Format("ScriptOutputLengthWarning", mappingLength, outputLength, OutputDeliveryConfirmLabel);
    }

    public string OutputDeliveryEditAdditionalNameLabel => Get(nameof(OutputDeliveryEditAdditionalNameLabel));
    public string OutputDeliveryDoneAdditionalNameLabel => Get(nameof(OutputDeliveryDoneAdditionalNameLabel));
    public string OutputConfirmationTargetLabel => Get(nameof(OutputConfirmationTargetLabel));
    public string OutputConfirmationModeLabel => Get("ModeLabel");
    public string OutputConfirmationFlashMapLabel => Get(nameof(OutputConfirmationFlashMapLabel));
    public string OutputConfirmationSizeLabel => Get(nameof(OutputConfirmationSizeLabel));
    public string OutputConfirmationInputsLabel => Get(nameof(OutputConfirmationInputsLabel));
    public string OutputConfirmationTpFirmwareLabel => Get(nameof(OutputConfirmationTpFirmwareLabel));
    public string OutputConfirmationLooseTpFirmwareHint => Get(nameof(OutputConfirmationLooseTpFirmwareHint));
    public string OutputConfirmationLooseHint => Get(nameof(OutputConfirmationLooseHint));
    public string OutputConfirmationGeneratedHint => Get(nameof(OutputConfirmationGeneratedHint));

    internal string FormatOutputWarningsTitle(int count)
    {
        return Format("OutputWarningsTitle", count);
    }

    internal string FormatOutputWarningsReady(int count)
    {
        return Format(count == 1 ? "OutputWarningsReadySingle" : "OutputWarningsReady", count);
    }

    internal string FormatExpectedInputSizeLabel(string bindingId)
    {
        string role = bindingId == CompositionAddressSpaceIds.DpAbInput ? "DP" : GetOutputInputLabel(bindingId);
        return Format("ExpectedInputSizeLabel", role);
    }

    public string OutputConfirmationEventLabel => Get(nameof(OutputConfirmationEventLabel));

    internal string FormatOutputConfirmationFlashMapHint(string mapId)
    {
        return Format("OutputConfirmationFlashMapHint", mapId);
    }

    internal string FormatOutputBundleContents(int count, bool hasTpFirmware)
    {
        return Format("OutputBundleContents", hasTpFirmware ? " + TPFW" : string.Empty, count);
    }

    internal static string GetOutputInputLabel(string bindingId)
    {
        return bindingId switch
        {
            CompositionAddressSpaceIds.DpAbInput => "DP AB Code",
            CompositionAddressSpaceIds.TpAInput => "TP A",
            CompositionAddressSpaceIds.TpBInput => "TP B",
            _ => GetInputArtifactRoleLabel(bindingId),
        };
    }

    internal string FormatOutputTopology(TopologyRequirement? requirement)
    {
        return requirement?.Kind switch
        {
            TopologyRequirementKind.SingleChip => Get("TopologySingle"),
            TopologyRequirementKind.Cascade => Get("TopologyCascade"),
            TopologyRequirementKind.ExactCount => $"{requirement.ExactChipCount} IC",
            TopologyRequirementKind.None => string.Empty,
            _ => string.Empty,
        };
    }

    internal string FormatOutputInputWarning(CompositionOutputInputSummary input)
    {
        return string.Join(Environment.NewLine, FormatOutputInputWarnings(input).Select(static warning => warning.Detail));
    }

    /// <summary>Warning texts of one confirmed input; a code is returned only when it has no wording of its own.</summary>
    internal IReadOnlyList<(string Detail, string? Code)> FormatOutputInputWarnings(CompositionOutputInputSummary input)
    {
        var warnings = new List<(string Detail, string? Code)>();
        var codes = new HashSet<string>(StringComparer.Ordinal);
        if (input.Inspection is { Severity: CompiledInputArtifactInspectionSeverity.Warning } inspection)
        {
            _ = codes.Add(inspection.IssueCode);
            warnings.Add(GetIgnoredTrailingInputDescription(inspection) is { } trailing
                ? (trailing, null) : FormatWarning(inspection.IssueCode));
        }
        if (input.InspectionLifecycle == AuthoringSlotLifecycle.Warning)
        {
            string code = input.InspectionIssueCode ?? string.Empty;
            if (codes.Add(code)) { warnings.Add(FormatWarning(code)); }
        }
        foreach (CompiledInputArtifactInspectionAdvisory advisory in input.InspectionAdvisories)
        {
            if (codes.Add(advisory.IssueCode)) { warnings.Add(FormatWarning(advisory.IssueCode)); }
        }
        return warnings;

        (string Detail, string? Code) FormatWarning(string code)
        {
            // A confirmation row has no title of its own, so it leads with the headline of the input card.
            if (GetInputIssueHelp(code, CompositionIssueSeverity.Warning, input.Inspection?.DiagnosticEvidence, input.Inspection) is { } help)
            {
                return (help.Title + Environment.NewLine + help.Detail, null);
            }
            return code == InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown ? (AbUnknownVersionWarning, null)
                : (Get("InputHasWarning") + Environment.NewLine + Format("ConfirmInput", GetOutputInputLabel(input.BindingId)),
                    code.Length == 0 ? null : code);
        }
    }

    internal string FormatOutputNumber(IcNumberSelection selection)
    {
        return selection.Mode == IcNumberInputMode.SingleSelector ? Get("TopologySingle") :
            string.Join(" / ", selection.Parts.Select(part => part switch
            {
                IcNumberSelectionTokens.Cascade => Get("TopologyCascade"),
                IcNumberSelectionTokens.CascadeTwoToEight => Get("TopologyCascadeTwoToEight"),
                _ => selection.Mode == IcNumberInputMode.NumericSelector ? $"{part} IC" : part,
            }));
    }
}
