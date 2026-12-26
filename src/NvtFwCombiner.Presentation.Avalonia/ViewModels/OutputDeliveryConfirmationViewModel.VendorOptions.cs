using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class OutputDeliveryConfirmationViewModel
{
    public VendorOptionsViewModel VendorOptions { get; }

    public string DeliveryOutputFileName => VendorOptions.ResolveOutputFileName(OutputFileName);

    public string DeliveryAdditionalOutputFileName => VendorOptions.ResolveOutputFileName(AdditionalOutputFileName);

    public bool HasVendorWarning => CanConfirm && !HasValidationMessage && VendorOptions.Warning.Length > 0;

    /// <summary>Shows the bytes that the vendor settings add to a file next to its own size.</summary>
    private static string VendorOutputSize(long currentLength, long length)
    {
        if (length == currentLength)
        {
            return FormatOutputBytes(currentLength);
        }
        long difference = length - currentLength;
        return $"{FormatOutputMagnitude(currentLength)} {(difference >= 0 ? "+" : "−")} " +
            string.Format(CultureInfo.CurrentCulture, "{0:N0} B ({1})", Math.Abs(difference), FormatInputBytes(length));
    }

    private void NotifyVendorOptions()
    {
        OnPropertyChanged(nameof(DeliveryOutputFileName));
        OnPropertyChanged(nameof(DeliveryAdditionalOutputFileName));
        OnPropertyChanged(nameof(FlashOutputSize));
        OnPropertyChanged(nameof(AdditionalOutputSize));
        OnPropertyChanged(nameof(BuildReadinessSummary));
        OnPropertyChanged(nameof(HasVendorWarning));
    }

    private void RefreshVendorOptions()
    {
        _ = RefreshValidation();
    }
}
