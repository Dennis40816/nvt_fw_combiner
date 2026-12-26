// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class GeneralSelectedFileText
{
    internal static string FormatGeneralSelectedFileWarning(this ShellTextResources text, CompositionIssue issue)
    {
        return issue.Code switch
        {
            GeneralSelectedFileWarningCodes.Changed => text.Get("SelectedFileChanged"),
            GeneralSelectedFileWarningCodes.Unavailable => text.Get("SelectedFileUnavailable"),
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }
}
