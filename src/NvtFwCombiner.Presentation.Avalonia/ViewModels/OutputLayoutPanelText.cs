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

    /// <summary>A range as the layout card draws it, with an en dash.</summary>
    internal static string NodeRange(long start, long endExclusive)
    {
        return $"{Address(start)}–{Address(endExclusive - 1)}";
    }

    internal static string Length(long length)
    {
        return FormattableString.Invariant($"len 0x{length:X}");
    }

    internal static string KiB(long length)
    {
        if (length < 1024) { return FormattableString.Invariant($"{length} B"); }
        double value = length / 1024d;
        return (Math.Round(value, 1) == value ? string.Empty : "≈ ") + FormattableString.Invariant($"{value:0.#} KiB");
    }

    internal static string Device(string ic, MemoryLayoutSnapshot layout)
    {
        return ic + (layout.ChipCount is { } count ? FormattableString.Invariant($" · {count} IC") : string.Empty)
            + FormattableString.Invariant($" · {layout.Capacity * 8 / (1024d * 1024):0.###} Mbit");
    }

    internal ShellTextResources Shell => shell;
    internal string BankView => shell.SelectLanguage("Bank view", "Bank 檢視");
    internal string SharedInput => shell.SelectLanguage("Shared inputs", "共用輸入");
    internal static string InputTitle(MemoryLayoutInputArea input, bool ab)
    {
        MemoryArtifactKind kind = input.ArtifactKind;
        return kind == MemoryArtifactKind.Dp ? "DP BIN"
            : kind == MemoryArtifactKind.DpAb ? "DP AB"
            : kind == MemoryArtifactKind.Tp ? "TP BIN"
            : kind == MemoryArtifactKind.TpA ? "TPA"
            : kind == MemoryArtifactKind.TpB ? "TPB"
            : kind == MemoryArtifactKind.Ldc ? (ab ? "LDC AB" : "LDC BIN")
            : ShellTextResources.GetOutputInputLabel(input.SourceSlotId);
    }

    /// <summary>Inside one bank the shared AB display file is named after that bank; otherwise null.</summary>
    internal static string? BankInputTitle(MemoryLayoutNode node, MemoryLayoutSnapshot layout)
    {
        if (node is not { Kind: MemoryLayoutNodeKind.Input, File: MemoryArtifactKind.DpAb }) { return null; }
        int bank = layout.Banks.ToList().FindIndex(bank => node.Ranges.All(bank.Range.Contains));
        return bank < 0 ? null : $"DP {(char)('A' + bank)}";
    }

    internal string Title => shell.SelectLanguage("Output layout", "輸出配置");
}
