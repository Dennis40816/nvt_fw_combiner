using Avalonia.Input;
using Avalonia.Interactivity;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    private void BuildMergeButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, () => OpenBuildSettingsAsync(sender, OpenMergeBuildSettingsAsync));
    }

    internal static async Task<bool> OpenMergeBuildSettingsAsync(MainWindowViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!viewModel.Merge.CanBuildMerge)
        {
            return false;
        }

        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        return true;
    }

    private void BuildReplaceButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, () => OpenBuildSettingsAsync(
            sender, static viewModel => OpenReplaceBuildSettingsAsync(viewModel.Replace)));
    }

    private async Task OpenBuildSettingsAsync(
        object? sender, Func<MainWindowViewModel, Task<bool>> openSettings)
    {
        if (DataContext is not MainWindowViewModel viewModel) { return; }
        NavigationMethod returnMethod = Views.ModalInitialFocus.ReturnMethod(sender as IInputElement);
        if (await openSettings(viewModel)) { CaptureOutputDeliveryReturnFocus(viewModel, sender, returnMethod); }
    }

    internal static async Task<bool> OpenReplaceBuildSettingsAsync(ReplacePresentationViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!viewModel.CanBuildReplace)
        {
            return false;
        }

        if (viewModel.IsCtrlRamReplaceModeSelected)
        {
            return await viewModel.RequestCtrlRamBuildSettingsAsync();
        }

        _ = await viewModel.RequestBuildOutputDeliveryAsync();
        return true;
    }
}
