using System.Globalization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record OutputConfirmationInputRow(string FileName, string Size, string Role, string Warning, string Sha256)
{
    public bool HasWarning => !string.IsNullOrWhiteSpace(Warning);
}

internal sealed record OutputConfirmationCheck(string Label, string Value);
internal sealed record OutputConfirmationWarningRow(string Role, string Detail, string? Code = null);

internal sealed partial class OutputDeliveryConfirmationViewModel
{
    private CompositionOutputConfirmationSummary? Confirmation => _request?.Proposal.Confirmation;

    public bool HasConfirmation => Confirmation is not null;
    public string InputSourcesSummary => string.Format(CultureInfo.CurrentCulture, Text.OutputDeliverySourcesSummaryFormat, Confirmation?.Inputs.Count ?? 0);
    public string TargetSummary
    {
        get
        {
            if (Confirmation is not { } summary) { return string.Empty; }
            string topology = summary.IcNumber is { } number ? Text.FormatOutputNumber(number) :
                Text.FormatOutputTopology(summary.TopologyRequirement);
            return string.IsNullOrWhiteSpace(topology) ? summary.IcId : $"{summary.IcId} · {topology}";
        }
    }
    public string ModeSummary => Confirmation is not { } summary ? string.Empty :
        WorkflowModeDisplayConverters.GetDisplayName(summary.WorkflowId);
    public string FlashMapSummary => Confirmation?.FlashMap is { } map
        ? map.DisplayName ?? map.MapId : Text.FirmwareSlotNotApplicableLabel;
    public string? FlashMapHint => Confirmation?.FlashMap is { } map ? Text.FormatOutputConfirmationFlashMapHint(map.MapId) : null;
    public string FlashOutputSize => Confirmation is { } summary ? VendorOutputSize(summary.OutputLengthBytes,
        VendorOptions.OutputLength ?? summary.OutputLengthBytes) : string.Empty;
    public string AdditionalOutputSize => _request?.AdditionalDelivery is { } delivery ? VendorOutputSize(delivery.SourceRange.Length,
        VendorOptions.GetOutputLength(delivery.SourceRange.Length)) : string.Empty;
    public string? TpFirmwareFileName => _request?.Proposal.TpFirmwareFileName;
    public bool HasTpFirmware => TpFirmwareFileName is not null;
    // Bundle-only delivery names TPFW in DeliveryDescription; the 760-high frame has no room for this row there.
    public bool ShowsTpFirmwareRow => HasTpFirmware && (!BundleEnabled || ShowsBundleContents);
    public bool HasGeneratedInputs => Confirmation?.HasGeneratedInputs == true;
    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);
    // The fill byte message shows once, under the fill byte field; every other message keeps the full-width row above the buttons.
    public bool HasFillByteFix => FillByteOptions is { IsValid: false };
    public bool HasBlockingMessage => HasValidationMessage && !HasFillByteFix;
    public bool ShowsBundleContents => BundleEnabled && AdditionalDeliveryEnabled;
    public string DeliveryDescription => BundleEnabled && !AdditionalDeliveryEnabled
        ? Text.FormatOutputBundleContents(Sources.Count, HasTpFirmware) : Text.OutputDeliveryBundleLabel;
    public string LooseDeliveryHint => HasTpFirmware ? Text.OutputConfirmationLooseTpFirmwareHint : Text.OutputConfirmationLooseHint;
    public bool UsesIssueSnapshot => Confirmation?.IssueSnapshot is not null &&
        Confirmation.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge or ExperienceIds.GeneralMerge;
    internal CompositionIssueSnapshot? IssueSnapshot => UsesIssueSnapshot ? Confirmation!.IssueSnapshot : null;
    public int WarningCount => UsesIssueSnapshot ? Confirmation!.IssueSnapshot!.WarningOccurrenceCount : WarningRows.Count;
    public IReadOnlyList<OutputConfirmationWarningRow> WarningRows => IssueSnapshot is { } snapshot
        ? MergeIssueProjection.FormatWarningRows(snapshot, Text, _issueLocationName, id =>
            Confirmation!.Inputs.FirstOrDefault(input => input.SlotId == id || input.BindingId == id)?.SourceFileName)
        : Confirmation?.Inputs.SelectMany(input =>
        Text.FormatOutputInputWarnings(input).Select(warning => new OutputConfirmationWarningRow(
            ShellTextResources.GetOutputInputLabel(input.BindingId), warning.Detail, warning.Code))).ToArray() ?? [];
    public bool HasInputWarnings => WarningCount > 0;
    public string BuildWarningsTitle => Text.FormatOutputWarningsTitle(WarningCount);
    public string BuildReadinessSummary => HasVendorWarning ? VendorOptions.Warning : HasInputWarnings
        ? Text.FormatOutputWarningsReady(WarningCount) : Text.OutputDeliveryReadySummary;

    public IReadOnlyList<OutputConfirmationInputRow> InputRows => Confirmation?.Inputs.Select(input =>
        new OutputConfirmationInputRow(input.SourceFileName, FormatInputBytes(input.SizeBytes),
            ShellTextResources.GetOutputInputLabel(input.BindingId), Text.FormatOutputInputWarning(input), input.Sha256)).ToArray() ?? [];

    public IReadOnlyList<OutputConfirmationCheck> ExpectedInputChecks => Confirmation?.Inputs
        .Where(input => input.ExpectedLengths.Count > 0)
        .Select(input => new OutputConfirmationCheck(ShellTextResources.GetOutputInputLabel(input.BindingId),
            Text.FormatExpectedInputSizeLabel(input.BindingId) + ": " +
            string.Join(" / ", input.ExpectedLengths.Select(FormatInputBytes)))).ToArray() ?? [];

    public IReadOnlyList<OutputConfirmationCheck> EventBufferChecks => Confirmation?.Inputs
        .Where(input => input.EventBufferFormat is not null)
        .Select(input => new OutputConfirmationCheck(ShellTextResources.GetOutputInputLabel(input.BindingId),
            $"{Text.OutputConfirmationEventLabel}: 0x{input.EventBufferFormat!.RawByte:X2} - {input.EventBufferFormat.PreferredDisplayName}")).ToArray() ?? [];

    public bool HasEventBufferChecks => EventBufferChecks.Count > 0;
    public bool HasSourceChecks => ExpectedInputChecks.Count > 0 || HasEventBufferChecks;

    private static string FormatOutputBytes(long bytes)
    {
        return $"{FormatOutputMagnitude(bytes)} ({FormatInputBytes(bytes)})";
    }

    private static string FormatOutputMagnitude(long bytes)
    {
        return bytes >= 1048576
            ? string.Format(CultureInfo.CurrentCulture, "{0:0.###} MiB", bytes / 1048576d)
            : string.Format(CultureInfo.CurrentCulture, "{0:0.###} KiB", bytes / 1024d);
    }

    private static string FormatInputBytes(long bytes)
    {
        return string.Format(CultureInfo.CurrentCulture, "{0:N0} bytes", bytes);
    }

    private void NotifySummary()
    {
        OnPropertyChanged(nameof(HasVendorWarning));
        OnPropertyChanged(nameof(HasConfirmation));
        OnPropertyChanged(nameof(TargetSummary));
        OnPropertyChanged(nameof(ModeSummary));
        OnPropertyChanged(nameof(FlashMapSummary));
        OnPropertyChanged(nameof(FlashMapHint));
        OnPropertyChanged(nameof(FlashOutputSize));
        OnPropertyChanged(nameof(AdditionalOutputSize));
        OnPropertyChanged(nameof(TpFirmwareFileName));
        OnPropertyChanged(nameof(HasTpFirmware));
        OnPropertyChanged(nameof(ShowsTpFirmwareRow));
        OnPropertyChanged(nameof(LooseDeliveryHint));
        OnPropertyChanged(nameof(HasGeneratedInputs));
        OnPropertyChanged(nameof(HasInputWarnings));
        OnPropertyChanged(nameof(WarningRows));
        OnPropertyChanged(nameof(UsesIssueSnapshot));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(BuildWarningsTitle));
        OnPropertyChanged(nameof(BuildReadinessSummary));
        OnPropertyChanged(nameof(InputRows));
        OnPropertyChanged(nameof(InputSourcesSummary));
        OnPropertyChanged(nameof(ExpectedInputChecks));
        OnPropertyChanged(nameof(EventBufferChecks));
        OnPropertyChanged(nameof(HasEventBufferChecks));
        OnPropertyChanged(nameof(HasSourceChecks));
        OnPropertyChanged(nameof(ShowsBundleContents));
        OnPropertyChanged(nameof(DeliveryDescription));
    }
}
