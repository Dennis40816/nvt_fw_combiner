namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    public bool IsFirmwareMismatchNoticeOpen => IsFirmwareIcMismatchModalOpen || IsFirmwareNumberMismatchModalOpen;

    public ToastModel? FirmwareMismatchNotice => FirmwareMismatchNoticeProjection.Create(this);
}
