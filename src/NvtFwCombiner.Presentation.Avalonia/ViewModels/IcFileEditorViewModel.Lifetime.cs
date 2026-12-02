namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class IcFileEditorViewModel : IDisposable
{
    public void Dispose()
    {
        Deactivate();
        GC.SuppressFinalize(this);
    }
}
