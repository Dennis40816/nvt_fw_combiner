using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Confirmation labels distinguish input roles from delivered files and canonical selector tokens.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class OutputConfirmationLabelTests
{
    /// <summary>The DP advisory separates its localized headline, supplied lengths and next step.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonstandardDpWarningSeparatesHeadlineFactsAndAction(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(
            chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status(
            "DP_NONSTANDARD_SIZE_WARNING", AuthoringSlotLifecycle.Warning,
            actualLength: 0x100000, expectedOuterLengths: [0x80000]);
        var input = new CompositionOutputInputSummary("dp-ab-input", "dp-ab-input", "dp.bin", 0x100000,
            [0x80000], null, status.InspectionLifecycle, status.InspectionIssueCode)
        { Inspection = status.Inspection };

        string warning = text.FormatOutputInputWarning(input);
        string expected = (chinese
            ? "DP BIN 大小為 1,048,576\u00a0位元組，預期\u00a0524,288\u00a0位元組。"
            : "DP BIN size is 1,048,576\u00a0bytes; expected\u00a0524,288\u00a0bytes.") + Environment.NewLine + text.Get("DpSizeWarningAction");
        Assert.Equal(text.Get("DpSizeMismatch") + Environment.NewLine + expected, warning);
        IssueCardViewModel card = text.CreateInputIssueCard(status, "DP_AB BIN");
        Assert.Equal(text.Get("DpSizeMismatch"), card.Summary);
        Assert.Equal(expected, card.Action);
        Assert.Equal(card.Summary, text.GetInputSlotInspectionStatus(status));
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", text.CreateInputIssueCard(status, "DP_AB BIN").DiagnosticCode);
    }

    /// <summary>A repeated data warning shown on its own still says what is wrong before the next step.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedDataWarningKeepsItsHeadline(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(
            chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status(
            "DP_UNIFORM_CONTENT_WARNING", AuthoringSlotLifecycle.Warning);
        var input = new CompositionOutputInputSummary("dp-ab-input", "dp-ab-input", "dp.bin", 4,
            [], null, status.InspectionLifecycle, status.InspectionIssueCode)
        { Inspection = status.Inspection };

        (string title, string detail) = text.GetInputIssueHelp("DP_UNIFORM_CONTENT_WARNING", "warning",
            inspection: status.Inspection)!.Value;

        Assert.Equal(title + Environment.NewLine + detail, text.FormatOutputInputWarning(input));
    }

    /// <summary>Expected alternatives and absent expectations keep the observed length visible.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonstandardDpWarningShowsEveryExpectedLengthAndActualOnlyFallback(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        AuthoringInputSlotStatus multiple = StandardMergeFeedbackTests.Status("DP_NONSTANDARD_SIZE_WARNING",
            AuthoringSlotLifecycle.Warning, actualLength: 0xC0000, expectedOuterLengths: [0x80000, 0x100000]);
        string detail = text.GetInputIssueHelp("DP_NONSTANDARD_SIZE_WARNING", "warning",
            inspection: multiple.Inspection)!.Value.Detail;
        Assert.Contains("786,432\u00a0" + (chinese ? "位元組" : "bytes"), detail, StringComparison.Ordinal);
        Assert.Contains("524,288 / 1,048,576\u00a0" + (chinese ? "位元組" : "bytes"), detail, StringComparison.Ordinal);

        AuthoringInputSlotStatus noExpected = StandardMergeFeedbackTests.Status("DP_NONSTANDARD_SIZE_WARNING",
            AuthoringSlotLifecycle.Warning, actualLength: 0xC0000, expectedOuterLengths: []);
        string fallback = text.GetInputIssueHelp("DP_NONSTANDARD_SIZE_WARNING", "warning",
            inspection: noExpected.Inspection)!.Value.Detail;
        Assert.Contains("786,432\u00a0" + (chinese ? "位元組" : "bytes"), fallback, StringComparison.Ordinal);
        Assert.DoesNotContain("524,288", fallback, StringComparison.Ordinal);
    }

    /// <summary>DP warning byte separators follow the confirmation's current-culture byte labels.</summary>
    [Fact]
    public void NonstandardDpWarningUsesCurrentCultureForByteLengths()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status("DP_NONSTANDARD_SIZE_WARNING",
                AuthoringSlotLifecycle.Warning, actualLength: 0xC0000, expectedOuterLengths: [0x80000, 0x100000]);
            string detail = ShellTextResources.For(ShellLanguage.English).GetInputIssueHelp(
                "DP_NONSTANDARD_SIZE_WARNING", "warning", inspection: status.Inspection)!.Value.Detail;
            Assert.Contains(0xC0000L.ToString("N0", CultureInfo.CurrentCulture) + "\u00a0bytes", detail, StringComparison.Ordinal);
            Assert.Contains(0x80000L.ToString("N0", CultureInfo.CurrentCulture) + " / " +
                0x100000L.ToString("N0", CultureInfo.CurrentCulture) + "\u00a0bytes", detail, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>Length and metadata warnings survive together, without repeated advisory codes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ConfirmationRetainsLengthAndMetadataWarnings(bool chinese, bool advisoryIsPrimary = false)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status("input.outer-length.warning",
            AuthoringSlotLifecycle.Warning, actualLength: 4, ignoredTrailingBytes: true);
        var advisory = new CompiledInputArtifactInspectionAdvisory(
            InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown,
            CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion);
        var input = new CompositionOutputInputSummary("tp-a-input", "tp-a-input", "input.bin", 4, [], null,
            status.InspectionLifecycle, advisoryIsPrimary ? advisory.IssueCode : status.InspectionIssueCode)
        {
            Inspection = status.Inspection,
            InspectionAdvisories = [advisory, advisory],
        };

        string warning = text.FormatOutputInputWarning(input);
        Assert.Equal(TrailingWarning(chinese) + Environment.NewLine +
            text.AbUnknownVersionWarning, warning);
    }

    private static string TrailingWarning(bool chinese)
    {
        return chinese
            ? "輸入檔尾端的 bytes 將被忽略。\n輸入：4\u00a0位元組 · 使用：2\u00a0位元組（source [0x0, 0x2)）· 忽略：2\u00a0位元組（source [0x2, 0x4)）"
            : "Trailing Input bytes will be ignored.\nInput: 4\u00a0bytes · Used: 2\u00a0bytes (source [0x0, 0x2)) · Ignored: 2\u00a0bytes (source [0x2, 0x4))";
    }

    /// <summary>A warning without its own wording shows plain text and keeps the code for the hover.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnmappedWarningKeepsCodeOutOfTheText(bool chinese)
    {
        const string code = "input.future.warning";
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var input = new CompositionOutputInputSummary("tp-a-input", "tp-a-input", "input.bin", 2, [], null,
            AuthoringSlotLifecycle.Warning, code);

        (string detail, string? hover) = Assert.Single(text.FormatOutputInputWarnings(input));

        Assert.Equal((chinese ? "所選 BIN 有警告。" : "The selected BIN has a warning.") + Environment.NewLine +
            (chinese ? "請確認這是預期的 TP A。" : "Confirm this is the intended TP A."), detail);
        Assert.Equal(code, hover);
    }

    /// <summary>The Traditional Chinese pending reason has no English fallback or doubled punctuation.</summary>
    [Fact]
    public void PendingInputWithoutReasonReadsInChinese()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        var member = new InputSelectionMemberReadiness(
            "tp-a-input", false, ResolvedChildReadiness.PendingInput, true, null, null);

        Assert.Equal("目前還無法判定此輸入。\n請先選擇 IC 並載入必要的輸入檔。", text.GetDpInputSelectionReadinessDetail(member));
    }

    /// <summary>A logical General Merge output does not claim a physical Flash map in either language.</summary>
    [AvaloniaFact]
    public async Task LogicalOutputShowsLocalizedNotApplicableMap()
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-logical-map");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        string source = workspace.Write("source.bin", [0xA5, 0x5A]);
        var mappings = new GeneralMappingDraftState([
            new GeneralMappingDraftRow("copy", source, new ByteRange(0, 2), new ByteRange(0, 2), 1, "confirmation")]);
        GeneralAuthoringSessionPreparation prepared = await host.GeneralAuthoring.PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge), "NT51926",
            new GeneralMergeDraftState(new GeneralMergeOutputInitializer(16), mappings), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(
            prepared.AcceptedSession!, TestContext.Current.CancellationToken)).Proposal!;
        Assert.Null(proposal.Confirmation!.FlashMap);
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming, () => ShellTextResources.For(language));
            vm.Open(new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null, _ => Task.CompletedTask));
            Assert.Equal(language == ShellLanguage.English ? "Not applicable" : "不適用", vm.FlashMapSummary);
            Assert.Null(vm.FlashMapHint);
        }
    }

    /// <summary>The confirmation reuses the input card's localized non-blocking version warning.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void UnknownVersionWarningMatchesAcceptedInputHelp(bool chinese, bool trailing = false)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status("ab.input.version-unknown", AuthoringSlotLifecycle.Warning,
            actualLength: trailing ? 4 : 2, ignoredTrailingBytes: trailing);
        var input = new CompositionOutputInputSummary("tp-a-input", "tp-a-input", "input.bin", 2, [], null,
            status.InspectionLifecycle, status.InspectionIssueCode)
        { Inspection = status.Inspection };
        string warning = text.FormatOutputInputWarning(input);
        Assert.Equal(trailing ? TrailingWarning(chinese) : text.GetInputSlotInspectionStatus(status), warning);
        Assert.DoesNotContain("ab.input.version-unknown", warning, StringComparison.Ordinal);
    }

    /// <summary>Using the same file in two roles shows two input rows but copies just one bundle source.</summary>
    [AvaloniaFact]
    public async Task SharedInputFileCountsRolesSeparatelyFromBundleCopies()
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-shared-source");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        byte[] input = new byte[0x40000];
        input[0x36001] = 0xFF;
        input[0x36017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(input, 0x36FFC);
        string path = workspace.PathFor("shared.bin");
        CompiledAuthoringSessionPreparation prepared = host.AbMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51932", null,
            [new("tp-a-input", path, input), new("tp-b-input", path, input)], AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded);
        CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(prepared.Snapshot!, TestContext.Current.CancellationToken)).Proposal!;
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            ShellTextResources text = ShellTextResources.For(language);
            Assert.All(proposal.Confirmation!.Inputs, input =>
            {
                Assert.Equal(AuthoringSlotLifecycle.Verified, input.InspectionLifecycle);
                Assert.Empty(text.FormatOutputInputWarning(input));
            });
        }
        var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming, () => ShellTextResources.For(ShellLanguage.English));
        vm.Open(new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null, _ => Task.CompletedTask));
        vm.SetBundleEnabled(true);
        vm.SetParentDirectory(workspace.Root);
        var modal = new OutputDeliveryConfirmationModal { DataContext = vm, IsOpen = true };
        var window = new Window { Content = modal };
        try
        {
            window.Show();
            Assert.Equal(2, vm.InputRows.Count);
            _ = Assert.Single(vm.Sources);
            Assert.Equal("2 input sources", modal.FindControl<TextBlock>("SourcesCountLabel")!.Text);
            Assert.Equal("1 input sources", vm.SourcesSummary);
            Assert.Equal("Flash BIN + 1 source files", vm.DeliveryDescription);
            Assert.Equal("AB Code", vm.ModeSummary);
            Assert.Equal("Common", vm.FlashMapSummary);
            string mapId = proposal.Confirmation!.FlashMap!.MapId;
            Assert.Equal($"Common means the shared flash map, not a version made for one project.\nA project name means that project's own flash map.\nMap ID: {mapId}", vm.FlashMapHint);
            Assert.Equal($"Common 代表使用共用（通用）的 Flash 配置，不是專案專屬版本。\n顯示專案名稱代表使用該專案專屬的 Flash 配置。\n配置編號：{mapId}",
                ShellTextResources.For(ShellLanguage.ChineseTraditional).FormatOutputConfirmationFlashMapHint(mapId));
            Assert.True(vm.CanConfirm);
        }
        finally { window.Close(); }
    }

    /// <summary>Display labels never expose internal cascade tokens and retain numeric units.</summary>
    [Theory]
    [InlineData("single", "Single", "單 IC")]
    [InlineData("2", "2 IC", "2 IC")]
    [InlineData("cascade", "Cascade", "串接")]
    [InlineData("cascade_2to8", "Cascade (2–8 IC)", "串接（2–8 IC）")]
    public void ConfirmationNumberUsesReadableLabels(string token, string english, string chinese)
    {
        IcNumberSelection selection = IcNumberSelection.FromToken(token);
        Assert.Equal(english, ShellTextResources.For(ShellLanguage.English).FormatOutputNumber(selection));
        Assert.Equal(chinese, ShellTextResources.For(ShellLanguage.ChineseTraditional).FormatOutputNumber(selection));
    }
}
