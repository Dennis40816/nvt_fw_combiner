namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static List<ReportInputGroupViewModel> CreateInputGroups(
        IReadOnlyList<ReportLineViewModel> inputs,
        ShellLanguage language)
    {
        if (inputs.Count == 0)
        {
            return [];
        }

        var text = ShellTextResources.For(language);
        List<ReportInputGroupViewModel> groups = [];
        AddInputGroup(
            groups,
            inputs,
            ReportInputClassifications.Base,
            text.Get("ReportInputBaseImage"),
            text.Get("ReportInputBaseImageHint"),
            text);
        AddInputGroup(
            groups,
            inputs,
            ReportInputClassifications.CtrlRam,
            text.Get("ReportInputCtrlRam"),
            text.Get("ReportInputCtrlRamHint"),
            text);
        AddInputGroup(
            groups,
            inputs,
            ReportInputClassifications.Other,
            text.Get("ReportInputOther"),
            text.Get("ReportInputOtherHint"),
            text);
        return groups;
    }

    private static void AddInputGroup(
        List<ReportInputGroupViewModel> groups,
        IReadOnlyList<ReportLineViewModel> inputs,
        string classification,
        string title,
        string detail,
        ShellTextResources text)
    {
        ReportLineViewModel[] rows = [.. inputs.Where(input =>
            string.Equals(input.Classification, classification, StringComparison.Ordinal))];
        if (rows.Length == 0)
        {
            return;
        }

        groups.Add(new ReportInputGroupViewModel(
            title,
            detail,
            rows,
            text.SizeLabel,
            text.MemoryAddressSpaceLabel));
    }
}
