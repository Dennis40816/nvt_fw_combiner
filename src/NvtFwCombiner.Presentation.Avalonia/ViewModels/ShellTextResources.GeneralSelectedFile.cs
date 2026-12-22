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
            GeneralSelectedFileWarningCodes.Changed => text.Format("SelectedFileChanged", fileName),
            GeneralSelectedFileWarningCodes.Unavailable => text.Format("SelectedFileUnavailable", fileName),
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }
}
