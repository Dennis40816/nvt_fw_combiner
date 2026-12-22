using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Localized feedback explains typed findings without changing their authority.</summary>
public sealed class StandardMergeFeedbackTests
{
    /// <summary>Focused client codes retain distinct bilingual zero/unreadable blocking feedback.</summary>
    [Theory]
    [InlineData("firmware-config.chip-count-required", false, "The TP firmware IC count is zero.")]
    [InlineData("firmware-config.chip-count-required", true, "TP 韌體的 IC 數量為零。")]
    [InlineData("firmware-config.chip-count-unreadable", false, "The TP firmware IC count could not be read.")]
    [InlineData("firmware-config.chip-count-unreadable", true, "無法讀取 TP 韌體的 IC 數量。")]
    public void TpChipCountErrorRetainsDistinctBlockingFeedback(string code, bool chinese, string expected)
    {
        AuthoringInputSlotStatus status = Status(code, AuthoringSlotLifecycle.Error);
        FirmwareSlotViewModel slot = Slot(status, chinese);

        Assert.Equal(code, status.InspectionIssueCode);
        Assert.True(slot.IsSemanticStateError);
        Assert.True(slot.BlocksBuild);
        Assert.Equal(expected, slot.InputInspectionStatus);
    }

    /// <summary>A repeated-data finding keeps its localized headline, action and non-blocking impact.</summary>
    [Theory]
    [InlineData("DP", false)]
    [InlineData("TP", false)]
    [InlineData("LDC", false)]
    [InlineData("DP", true)]
    [InlineData("TP", true)]
    [InlineData("LDC", true)]
    public void UniformWarningKeepsDiagnosticCodeOnlyInDetails(string input, bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string code = $"{input}_UNIFORM_CONTENT_WARNING";
        AuthoringInputSlotStatus status = Status(code, AuthoringSlotLifecycle.Warning);
        string detail = text.GetInputSlotInspectionStatus(status);

        Assert.Equal(text.Format("InputIssueRepeatedData", input), detail);
        Assert.DoesNotContain(code, detail, StringComparison.Ordinal);

        FirmwareSlotViewModel slot = Slot(status, chinese);
        Assert.True(slot.IsSemanticStateWarning);
        Assert.False(slot.IsSemanticStateVerified);
        Assert.False(slot.BlocksBuild);
        Assert.Equal(detail, slot.InputInspectionStatus);
        Assert.Equal(slot.IssueCard!.AutomationText, slot.SemanticStateAutomationText);
        Assert.DoesNotContain(code, slot.IssueCard.Summary, StringComparison.Ordinal);
        Assert.EndsWith(text.Get("InputIssueRepeatedDataDetail"), slot.IssueCard.Action, StringComparison.Ordinal);
        Assert.Equal(code, status.InspectionIssueCode);
        Assert.Equal(new byte[] { 0xA5, 0xA5 }, status.AcceptedBytes!.Value.ToArray());
    }

    /// <summary>Unrelated warnings show the approved fallback and retain the code on the input card.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownWarningKeepsApprovedSentenceAndDiagnosticCode(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string detail = text.GetInputSlotInspectionStatus(Status("OTHER_WARNING", AuthoringSlotLifecycle.Warning));
        Assert.Equal(chinese
            ? "所選 BIN 有警告。"
            : "The selected BIN has a warning.", detail);
        Assert.Equal("OTHER_WARNING", Slot(Status("OTHER_WARNING", AuthoringSlotLifecycle.Warning), chinese).IssueCard!.DiagnosticCode);
    }

    /// <summary>A code alone never changes terminal severity or invents non-blocking treatment.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ErrorAndVerifiedKeepTheirExistingMeaning(bool chinese)
    {
        FirmwareSlotViewModel error = Slot(Status("TP_UNIFORM_CONTENT_WARNING", AuthoringSlotLifecycle.Error), chinese);
        Assert.True(error.IsSemanticStateError);
        Assert.True(error.BlocksBuild);
        Assert.DoesNotContain(chinese ? "不會阻擋" : "does not block", error.InputInspectionStatus, StringComparison.Ordinal);
        FirmwareSlotViewModel verified = Slot(Status(InputArtifactInspectionIssueCodes.Ready, AuthoringSlotLifecycle.Verified), chinese);
        Assert.True(verified.IsSemanticStateVerified);
        Assert.False(verified.BlocksBuild);
        string expected = chinese ? "Ready：所選 BIN 已通過輸入檢查。"
            : "Ready: the selected BIN has passed the input checks.";
        Assert.Equal(expected, verified.InputInspectionStatus);
        Assert.Equal(expected, verified.SemanticStateDetail);
        Assert.Contains(expected, verified.SemanticStateAutomationText, StringComparison.Ordinal);
    }

    internal static FirmwareSlotViewModel Slot(AuthoringInputSlotStatus status, bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var slot = new FirmwareSlotViewModel("source", "TP BIN", "Select source", FirmwareSlotKind.Tp)
        {
            FilePath = @"C:\firmware\synthetic-input.bin",
        };
        slot.ApplyExperienceText(text);
        FirmwareInspectionProjection.ApplyInputSlotInspection(slot, status, text);
        return slot;
    }

    // This is a typed projection fixture, not an inspector/firmware Golden fixture.
    internal static AuthoringInputSlotStatus Status(string code, AuthoringSlotLifecycle lifecycle,
        int actualLength = 2, long requiredLength = 2, InputDiagnosticEvidence? evidence = null,
        bool ignoredTrailingBytes = false, IReadOnlyList<long>? expectedOuterLengths = null)
    {
        byte[] bytes = new byte[actualLength];
        Array.Fill(bytes, evidence?.RepeatedByte ?? 0xA5);
        FileStamp stamp = FileStamp.FromBytes(bytes);
        CompiledInputArtifactInspectionSeverity severity = lifecycle == AuthoringSlotLifecycle.Error
            ? CompiledInputArtifactInspectionSeverity.Blocking
            : lifecycle == AuthoringSlotLifecycle.Warning
                ? CompiledInputArtifactInspectionSeverity.Warning
                : CompiledInputArtifactInspectionSeverity.Valid;
        ByteRange accepted = new(0, ignoredTrailingBytes ? requiredLength : bytes.Length);
        string acceptedSha = FileStamp.FromBytes(bytes.AsSpan(0, checked((int)accepted.Length))).Sha256;
        var inspection = new CompiledInputArtifactInspectionResult(
            "source", "source", bytes.Length, stamp.Sha256, requiredLength, expectedOuterLengths ?? [],
            accepted, acceptedSha,
            ignoredTrailingBytes ? ByteRange.FromStartEndExclusive(requiredLength, bytes.Length) : null, severity, code,
            lifecycle == AuthoringSlotLifecycle.Error, ignoredTrailingBytes
                ? CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes
                : CompiledInputArtifactInspectionNextAction.None)
        {
            DiagnosticEvidence = evidence,
        };
        return new AuthoringInputSlotStatus(
            new CapabilityRouteIdentity("NT51929", ExperienceIds.StandardMerge, "none", "default"),
            new ResolutionToken("feedback-test"), new AuthoringRevision(1), new string('a', 64), new string('b', 64),
            new InputSelectionMemberReadiness("source", true, ResolvedChildReadiness.Ready, true, null, null),
            "source", lifecycle, stamp, inspection, acceptedBytes: bytes);
    }
}
