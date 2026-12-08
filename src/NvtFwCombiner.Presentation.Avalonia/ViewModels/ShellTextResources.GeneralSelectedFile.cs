// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class GeneralSelectedFileText
{
    internal static string FormatGeneralSelectedFileWarning(this ShellTextResources text, CompositionIssue issue)
    {
        string fileName = issue.Arguments[1];
        return issue.Code switch
        {
            GeneralSelectedFileWarningCodes.Changed => text.SelectLanguage(
                $"{fileName} has changed. The output still uses the content accepted earlier. Pick the file again to use its current content.",
                $"{fileName} 已變更。輸出仍使用選取時的內容；若要使用目前的內容，請重新選取檔案。"),
            GeneralSelectedFileWarningCodes.Unavailable => text.SelectLanguage(
                $"{fileName} can no longer be read. The output still uses the content accepted earlier. Pick the file again to change it.",
                $"無法再讀取 {fileName}。輸出仍使用選取時的內容；若要變更內容，請重新選取檔案。"),
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }
}
