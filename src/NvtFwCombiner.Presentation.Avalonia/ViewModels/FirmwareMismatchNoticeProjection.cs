using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Projects the existing session prompt into a toast; it grants no authoring or Build authority.</summary>
internal static class FirmwareMismatchNoticeProjection
{
    internal static ToastModel? Create(WorkflowSessionPresentationViewModel session)
    {
        ShellTextResources text = session.Text;
        return session.IsFirmwareIcMismatchModalOpen
            ? new ToastModel(
                text.FirmwareIcMismatchTitle, text.FirmwareIcMismatchDetail, new ToastActions(
                    text.FileLabel, session.FirmwareIcMismatchFileName,
                    text.FirmwareIcMismatchCurrentLabel, session.FirmwareIcMismatchCurrentIc,
                    text.FirmwareIcMismatchDetectedLabel, session.FirmwareIcMismatchDetectedIc, string.Empty,
                    text.FirmwareIcMismatchKeepLabel, session.DismissFirmwareIcMismatchCommand,
                    text.FirmwareIcMismatchUseDetectedLabel, session.AcceptFirmwareIcMismatchCommand))
            : session.IsFirmwareNumberMismatchModalOpen
                ? new ToastModel(
                    text.FirmwareNumberMismatchTitle, text.FirmwareNumberMismatchDetail, new ToastActions(
                        text.FileLabel, session.FirmwareNumberMismatchFileName,
                        text.FirmwareNumberMismatchCurrentLabel, session.FirmwareNumberMismatchCurrentNumber,
                        text.FirmwareNumberMismatchDetectedLabel, session.FirmwareNumberMismatchDetectedNumber,
                        "(" + session.FirmwareNumberMismatchDetectedChipCount.ToString(CultureInfo.InvariantCulture) + " IC)",
                        text.FirmwareNumberMismatchCancelLabel, session.DismissFirmwareNumberMismatchCommand,
                        text.FirmwareNumberMismatchSwitchLabel, session.AcceptFirmwareNumberMismatchCommand))
                : null;
    }
}
