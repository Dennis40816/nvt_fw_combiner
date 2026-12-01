using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the typed warning of an exclusive merge whose overlapping sources agree.</summary>
internal static class ExclusiveMergeWarningText
{
    internal static (string Title, string Detail)? Find(ShellLanguage language, string code)
    {
        if (code != CompositionIssueCodes.ExecutionExclusiveMergeEqualValues)
        {
            return null;
        }

        return language == ShellLanguage.ChineseTraditional
            ? ("來源 slots 在重疊地址寫入相同值",
                "重疊的來源 slots 包含相同值。此警告不會阻擋 Build；地址與來源 slots 列於下方的原始診斷。")
            : ("Source slots overlap with the same value",
                "The overlapping source slots contain the same value. This warning does not block Build. Addresses and source slots are listed in the original diagnostic below.");
    }
}
