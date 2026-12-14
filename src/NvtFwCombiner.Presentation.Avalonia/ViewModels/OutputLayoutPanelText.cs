// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Component labels follow the shell language; supplied firmware descriptions stay opaque.</summary>
internal sealed class OutputLayoutPanelText(ShellTextResources shell)
{
    internal static OutputLayoutPanelText From(object? labels)
    {
        return new(labels as ShellTextResources ?? ShellTextResources.For(ShellLanguage.English));
    }

    internal static string Address(long offset)
    {
        return FormattableString.Invariant($"0x{offset:X5}");
    }

    internal static string AddressRange(long start, long endExclusive)
    {
        return $"{Address(start)}-{Address(endExclusive - 1)}";
    }

    internal static string Length(long length)
    {
        return FormattableString.Invariant($"len 0x{length:X}");
    }

    internal static string KiB(long length)
    {
        return FormattableString.Invariant($"{length / 1024d:0.###} KiB");
    }

    internal ShellTextResources Shell => shell;
    internal string BankView => shell.SelectLanguage("Bank view", "Bank 檢視");
    internal string SharedInput => shell.SelectLanguage("Shared inputs", "共用輸入");
    internal string PositionHint => shell.SelectLanguage("Select a block to inspect its details.", "選取區塊以查看細節。");
    internal string Title => shell.SelectLanguage("Output layout", "輸出配置");
    internal string Kept => shell.SelectLanguage("Kept from base", "保留基底內容");
    internal string NotWritten => shell.SelectLanguage("Not written", "不寫入");
    internal string Context => shell.SelectLanguage("Context", "相關內容");
    internal string ScaleUnavailable => shell.SelectLanguage("A shared scale is unavailable; all ranges remain in the list below.",
        "無法顯示共用刻度；所有範圍仍列於下方清單。");
    internal string PinCluster(int count)
    {
        return shell.SelectLanguage($"{count} nearby markers", $"{count} 個相鄰標記");
    }

    internal string Warning => shell.SelectLanguage("Warning", "警告");
    internal string Conflict => shell.SelectLanguage("Conflict", "衝突");
    internal string Partial => shell.SelectLanguage("Partial", "部分替換");
    internal string ShowWarning => shell.SelectLanguage("Show warning in Issues", "在問題清單看這則警告");
    internal string SmallBlocks(int count)
    {
        return shell.SelectLanguage($"{count} small blocks", $"{count} 個小區塊");
    }

    internal string Group(OutputLayoutGroupKind kind, MemoryWorkflowDisposition write)
    {
        return kind switch
        {
            OutputLayoutGroupKind.Write => shell.GetOutputLayoutStateLabel(write, MemoryObservedChange.NotObserved),
            OutputLayoutGroupKind.Kept => Kept,
            OutputLayoutGroupKind.NotWritten => NotWritten,
            OutputLayoutGroupKind.Context => Context,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    internal string Issues(int warnings, int errors)
    {
        var parts = new List<string>();
        if (errors > 0) { parts.Add(shell.SelectLanguage($"{errors} {(errors == 1 ? "error" : "errors")}", $"{errors} 則錯誤")); }
        if (warnings > 0) { parts.Add(shell.SelectLanguage($"{warnings} {(warnings == 1 ? "warning" : "warnings")}", $"{warnings} 則警告")); }
        return string.Join(" · ", parts);
    }
    internal string Badge(MemoryCoverageSegmentViewModel segment)
    {
        return !HasBadge(segment) ? string.Empty
            : segment.FillRole == MemoryCoverageFillRole.Conflict ? Conflict
            : segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Warning ? Warning
            : segment.ObservedChange != MemoryObservedChange.NotObserved
                ? shell.GetOutputLayoutStateLabel(segment.Disposition, segment.ObservedChange)
                : Partial;
    }
    internal static bool HasBadge(MemoryCoverageSegmentViewModel segment)
    {
        return segment.FillRole == MemoryCoverageFillRole.Conflict ||
            segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Warning ||
            segment.ObservedChange != MemoryObservedChange.NotObserved ||
            MemoryCoverageBarProjection.IsPartialReplacement(segment.DisplayParts);
    }
}
