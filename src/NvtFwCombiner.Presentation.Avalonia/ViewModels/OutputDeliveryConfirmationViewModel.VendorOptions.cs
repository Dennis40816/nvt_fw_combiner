namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class OutputDeliveryConfirmationViewModel
{
    public VendorOptionsViewModel VendorOptions { get; }

    public bool HasVendorWarning => CanConfirm && !HasValidationMessage && VendorOptions.Warning.Length > 0;

    private string VendorOutputSize(long currentLength)
    {
        if (VendorOptions.OutputLength is not { } length || length == currentLength)
        {
            return FormatOutputBytes(currentLength);
        }
        long difference = length - currentLength;
        return $"{FormatOutputMagnitude(currentLength)} {(difference >= 0 ? "+" : "−")} " +
            $"{FormatInputBytes(Math.Abs(difference))} ({FormatInputBytes(length)})";
    }

    private void NotifyVendorOptions()
    {
        OnPropertyChanged(nameof(FlashOutputSize));
        OnPropertyChanged(nameof(BuildReadinessSummary));
        OnPropertyChanged(nameof(HasVendorWarning));
    }
}
