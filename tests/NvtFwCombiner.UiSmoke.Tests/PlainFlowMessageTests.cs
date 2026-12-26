using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Plain flow messages reuse localized resources and existing facts.</summary>
public sealed class PlainFlowMessageTests
{
    /// <summary>Missing Replace inputs retain their plain lines across a live language switch.</summary>
    [Fact]
    public void ReplaceMissingInputsUseLocalizedLines()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.ShowReplaceCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51927";
        shell.WorkflowSession.SelectedNumber = "3";
        shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            shell.SelectedLanguage = language == ShellLanguage.English ? "English" : "Traditional Chinese";
            ShellTextResources text = shell.Text;
            Assert.Equal(text.Format("ReplaceSelectionBaseMissing", shell.Replace.ReplaceBaseSlot.Title),
                shell.Replace.ReplaceReadinessStatus);
            Assert.Equal(text.Get("ReplaceSelectionIncomplete"), shell.Replace.ReplaceSelectionRunHint);
            ReportLineViewModel empty = Assert.Single(shell.Replace.ReplaceSelectionRows);
            Assert.Equal<string>(text.Format("ReplaceSelectionEmpty", "DP/CtrlRAM").Split('\n'),
                [empty.Title, empty.Detail, empty.Meta]);
            ReportLineViewModel missingBase = Assert.Single(shell.Replace.ReplaceSelectionMissingRows,
                row => row.Title == text.Get("ReplaceSelectionBaseMissing").Split('\n')[0]);
            Assert.Equal<string>(text.Format("ReplaceSelectionBaseMissing", shell.Replace.ReplaceBaseSlot.Title).Split('\n'),
                [missingBase.Title, missingBase.Detail, missingBase.Meta]);
            ReportLineViewModel missingCtrlRam = Assert.Single(shell.Replace.ReplaceSelectionMissingRows,
                row => row.Title == text.Get("ReplaceSelectionCtrlRamMissing").Split('\n')[0]);
            Assert.Equal<string>(text.Get("ReplaceSelectionCtrlRamMissing").Split('\n'),
                [missingCtrlRam.Title, missingCtrlRam.Detail, missingCtrlRam.Meta]);
            Assert.Equal(text.Format("ReplaceSelectionCount", 0, 8), shell.Replace.ReplaceSelectionCountLabel);
            Assert.NotEmpty(shell.Replace.ReplaceLayoutSlots);
            Assert.All(shell.Replace.ReplaceLayoutSlots,
                slot => Assert.Equal(text.Get("ReplaceLayoutSlotUnavailable"), slot.Description));
            Assert.False(shell.Replace.CanBuildReplace);
        }
    }

    /// <summary>Unavailable editing and missing mode messages omit facts unavailable from the owner.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnavailableReplaceMessagesUseResources(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        Assert.Equal(text.Get("ReplaceModeMissing"), text.GetReplaceReadinessStatus("", false, "NT51927"));
        Assert.Equal(2, text.Get("ReplaceModeMissing").Split('\n').Length);
        Assert.Equal(text.Get("ReplaceLayoutSlotUnavailable"), text.ReplaceLayoutSlotUnavailable);
        Assert.Equal(2, text.ReplaceLayoutSlotUnavailable.Split('\n').Length);
        CtrlRamFirmwareVersionEditorViewModel editor = new(null, "", null, null, text, "base.bin");
        Assert.False(editor.CanEdit);
        Assert.Equal(text.Format("CtrlRamFirmwareVersionEditUnavailableDetail", "base.bin"), editor.Detail);
        Assert.Equal(3, editor.Detail.Split('\n').Length);
        Assert.True(editor.TryCreateDraft(out _));
    }

    /// <summary>Typed vendor problems select plain localized text without exposing raw codes or arguments.</summary>
    [Theory]
    [InlineData("vendor-options.unavailable", "VendorUnavailable", 2)]
    [InlineData("vendor-options.read-only", "VendorReadOnly", 2)]
    [InlineData("vendor-options.method-required", "VendorMethodRequired", 3)]
    [InlineData("vendor-options.unknown-choice", "VendorUnknownChoice", 2)]
    [InlineData("vendor-options.unknown-vendor", "VendorUnknownVendor", 2)]
    [InlineData("vendor-options.unknown-setting", "VendorUnknownSetting", 2)]
    [InlineData("vendor-options.future-reason", "VendorProblem", 2)]
    public void VendorProblemsChooseLocalizedResource(string code, string key, int lines)
    {
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            ShellTextResources text = ShellTextResources.For(language);
            var words = new VendorOptionsText(language);
            string message = words.Message(new UiPortMessage(code, []));
            Assert.Equal(text.Format(key, string.Empty), message);
            Assert.Equal(lines, message.Split('\n').Length);
            Assert.DoesNotContain(code, message, StringComparison.Ordinal);
            Assert.Empty(words.Message(null));
            Assert.Equal(text.Format("VendorUnverified", "crc32"), words.Unverified("crc32"));
            Assert.Equal(3, words.Unverified("crc32").Split('\n').Length);
        }
    }

    /// <summary>Memory conflicts retain the address space, exact half-open range and contributing mappings.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MemoryConflictIncludesExistingFacts(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string message = text.FormatMemoryLayoutConflictDetail("output", new ByteRange(0xA, 0x10), ["first", "second"]);
        Assert.Equal(text.Format("MemoryMappingConflict", "output", 0xA, 0x1A, "first, second"), message);
        Assert.Contains("[0xA, 0x1A)", message, StringComparison.Ordinal);
        Assert.Equal(3, message.Split('\n').Length);
    }
}
