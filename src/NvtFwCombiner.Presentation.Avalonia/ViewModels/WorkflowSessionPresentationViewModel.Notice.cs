namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    public bool IsFirmwareMismatchNoticeOpen => IsFirmwareIcMismatchModalOpen || IsFirmwareNumberMismatchModalOpen;

    public NoticeBarModel? FirmwareMismatchNotice => FirmwareMismatchNoticeProjection.Create(this);
}
