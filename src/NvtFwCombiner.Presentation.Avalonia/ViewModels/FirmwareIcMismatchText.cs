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
                ? text.SelectLanguage($"BIN header suggests {detected}", $"BIN header 顯示 {detected}")
                : text.SelectLanguage($"File name suggests {detected}", $"檔名顯示 {detected}"),
            (header
                ? text.SelectLanguage(
                    $"Because the header text of this BIN names {detected}, the app suggests switching from {current} to {detected}.",
                    $"因為這個 BIN 的 header 文字寫的是 {detected}，建議從目前的 {current} 切換到 {detected}。")
                : text.SelectLanguage(
                    $"Because the file name contains {detected}, the app suggests switching from {current} to {detected}.",
                    $"因為檔名含有 {detected}，建議從目前的 {current} 切換到 {detected}。")) +
            text.SelectLanguage(
                $" Switch only if this BIN is for {detected}. This prompt does not check or change the BIN.",
                $"確定這個 BIN 是給 {detected} 用再切換。此提示不會檢查或修改 BIN。"),
            new ToastActions(
                text.FileLabel, session.FirmwareIcMismatchFileName,
                text.SelectLanguage("Current IC", "目前 IC"), current,
                header ? text.SelectLanguage("IC in BIN header", "BIN header 中的 IC")
                    : text.SelectLanguage("IC in file name", "檔名中的 IC"), detected, string.Empty,
                text.SelectLanguage($"Keep {current}", $"維持 {current}"), session.DismissFirmwareIcMismatchCommand,
                text.SelectLanguage($"Switch to {detected}", $"切換到 {detected}"), session.AcceptFirmwareIcMismatchCommand));
    }
}
