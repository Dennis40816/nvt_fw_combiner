// Copyright (c) 2026 Dennis Liu. All rights reserved.
namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Standalone output-layout text using the existing shell language selection.</summary>
internal sealed class OutputLayoutPartsTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    internal static OutputLayoutPartsTextResources From(object? labels)
    {
        return labels as OutputLayoutPartsTextResources ?? new(
            (labels as ShellTextResources)?.Language ?? ShellLanguage.English);
    }

    internal string Zoom => _text.MemoryCtrlRamDetailLabel;
    internal string BankView => _text.SelectLanguage("Bank view", "Bank 檢視");
    internal string SharedInput => _text.SelectLanguage("Shared inputs", "共用輸入");
    internal string PositionHint => _text.SelectLanguage("Select a block to inspect its details.", "選取區塊以查看細節。");
}
