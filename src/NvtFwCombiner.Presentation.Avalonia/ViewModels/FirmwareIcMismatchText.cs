namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Wording of the IC suggestion toast; it names where the IC came from, the IC itself and the current IC.</summary>
internal static class FirmwareIcMismatchText
{
    internal static ToastModel Create(WorkflowSessionPresentationViewModel session)
    {
        ShellTextResources text = session.Text;
        string detected = session.FirmwareIcMismatchDetectedIc;
        string current = session.FirmwareIcMismatchCurrentIc;
        bool header = session.FirmwareIcMismatchHintSource == FirmwareIcHintSource.PrintableHeader;
        return new ToastModel(
            header
                ? text.Format("IcMismatchHeaderTitle", detected)
                : text.Format("IcMismatchFileNameTitle", detected),
            (header
                ? text.Format("IcMismatchHeaderDetail", detected, current)
                : text.Format("IcMismatchFileNameDetail", detected, current)) +
            text.Format("IcMismatchSwitchWarning", detected),
            new ToastActions(
                text.FileLabel, session.FirmwareIcMismatchFileName,
                text.Get("IcMismatchCurrent"), current,
                header ? text.Get("IcMismatchHeader")
                    : text.Get("IcMismatchFileName"), detected, string.Empty,
                text.Format("IcMismatchKeep", current), session.DismissFirmwareIcMismatchCommand,
                text.Format("IcMismatchSwitch", detected), session.AcceptFirmwareIcMismatchCommand));
    }
}
