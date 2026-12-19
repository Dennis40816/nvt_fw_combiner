// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>General rows select the localized headline and render only their typed admission facts.</summary>
    [Theory]
    [InlineData(GeneralAuthoringIssueCodes.TargetIntersection, "MappingTargetIntersection")]
    [InlineData(GeneralAuthoringIssueCodes.SourceOutOfBounds, "MappingSourceOutOfBounds")]
    [InlineData(GeneralAuthoringIssueCodes.InputResourceMissing, "MappingInputResourceMissing")]
    [InlineData(GeneralAuthoringIssueCodes.MappingCountExceeded, "MappingCountExceeded")]
    [InlineData(GeneralAuthoringIssueCodes.TotalWriteBytesExceeded, "MappingTotalWriteExceeded")]
    [InlineData(GeneralAuthoringIssueCodes.TotalWriteBytesOverflow, "MappingTotalWriteExceeded")]
    [InlineData(GeneralAuthoringIssueCodes.FileSizeExceeded, "MappingFileSizeExceeded")]
    [InlineData(GeneralAuthoringIssueCodes.TrustedParentSlotMissing, "MappingSlotMissing")]
    [InlineData(GeneralAuthoringIssueCodes.InputResourceDuplicate, "MappingInputDuplicate")]
    [InlineData(GeneralAuthoringIssueCodes.SlotLengthRejected, "MappingSlotLengthRejected")]
    [InlineData(GeneralAuthoringIssueCodes.EffectiveLimitsEmpty, "MappingLimitsEmpty")]
    [InlineData("general.future-refusal", "MergeIssueMappingRefused")]
    public void GeneralMessagesUseAdmissionFactsAndLocalizedActions(string code, string key)
    {
        foreach (ShellLanguage language in MessageLanguages)
        {
            ShellTextResources text = ShellTextResources.For(language);
            GeneralAuthoringAdmissionResult admission = MessageAdmission(code);
            CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
                new(Identity, new CapabilityActionAvailability([])), [], generalAdmission: new(Identity, admission));
            MergeIssueProjection projection = new();
            projection.Publish(snapshot, text, InputName, general: admission);
            IssueListItem item = Assert.Single(projection.Model!.Issues);
            IssueMessage message = Assert.IsType<IssueMessage>(item.Message);
            Assert.Equal(text.Get(key), item.Sentence);
            Assert.Equal(item.Sentence, message.Headline);
            Assert.Equal(text.Get(key + "Action"), message.Action);
            Assert.Equal(code, message.Code);
            string? expected = code switch
            {
                GeneralAuthoringIssueCodes.TargetIntersection => text.FormatInvariant("MappingIntersectionFacts",
                    "Input 1 · Input 2", "output-image [0xE, 0x12)"),
                GeneralAuthoringIssueCodes.MappingCountExceeded => text.FormatInvariant("MappingCountFacts", 2, 1),
                GeneralAuthoringIssueCodes.TotalWriteBytesExceeded or GeneralAuthoringIssueCodes.TotalWriteBytesOverflow =>
                    text.FormatInvariant("MappingTotalWriteFacts", 12, 8),
                GeneralAuthoringIssueCodes.FileSizeExceeded => "Input 1 · first.bin: " + text.FormatInvariant("MappingFileSizeFacts", 10, 8),
                GeneralAuthoringIssueCodes.SourceOutOfBounds => "Input 1 · first.bin: " + text.FormatInvariant("MappingSourceFacts", "[0x4, 0xC)", 10),
                GeneralAuthoringIssueCodes.TrustedParentSlotMissing => text.FormatInvariant("MappingSlotMissingFacts", "Input 1 · first.bin", "Input 2"),
                GeneralAuthoringIssueCodes.SlotLengthRejected => "Input 1 · first.bin: " + text.FormatInvariant("MappingSlotLengthFacts", 10,
                    text.FormatInvariant("MappingSlotAllowedFacts", "2, 4")),
                _ => null,
            };
            Assert.Equal(expected, message.ValueSentence);
            Assert.DoesNotContain("Engine diagnostic", message.Tooltip, StringComparison.Ordinal);
        }
    }

    /// <summary>An interval-only slot reports its actual length and both accepted boundaries.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SlotLengthMessageUsesIntervalWhenNoDiscreteLengthsAreDeclared(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        GeneralAuthoringAdmissionResult admission = MessageAdmission(GeneralAuthoringIssueCodes.SlotLengthRejected, interval: true);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], generalAdmission: new(Identity, admission));
        MergeIssueProjection projection = new();
        projection.Publish(snapshot, text, InputName, general: admission);
        Assert.Equal("Input 1 · first.bin: " + text.FormatInvariant("MappingSlotLengthFacts", 10,
            text.FormatInvariant("MappingSlotIntervalFacts", 2, 4)), Assert.Single(projection.Model!.Issues).Message!.ValueSentence);
    }

    /// <summary>Missing admission context cannot invent a count, file length or limit.</summary>
    [Fact]
    public void GeneralMessageWithoutAdmissionDoesNotInventNumbers()
    {
        GeneralAuthoringAdmissionResult admission = MessageAdmission(GeneralAuthoringIssueCodes.MappingCountExceeded);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], generalAdmission: new(Identity, admission));
        MergeIssueProjection projection = new();
        projection.Publish(snapshot, ShellTextResources.For(ShellLanguage.English));
        Assert.Null(Assert.Single(projection.Model!.Issues).Message!.ValueSentence);
    }

    /// <summary>AB values come from the producer's one-byte ranges in their own captured files.</summary>
    [Theory]
    [InlineData("firmware-config.chip-count-required", "TpChipCountRequired", "AbCountFacts", 0, 0)]
    [InlineData("AB_TP_TOPOLOGY_MISMATCH", "AbTpTopologyMismatch", "AbPairCountFacts", 2, 3)]
    [InlineData("AB_TP_TOPOLOGY_SELECTION_MISMATCH", "AbTpTopologySelectionMismatch", "AbPairCountFacts", 2, 2)]
    [InlineData("AB_FORMAT_MISMATCH", "AbFormatMismatch", "AbFormatFacts", 0x97, 0x84)]
    public void AbMessagesUseCapturedValuesFilesAndSelectedTopology(string code, string key, string factsKey, byte a, byte b)
    {
        foreach (ShellLanguage language in MessageLanguages)
        {
            ShellTextResources text = ShellTextResources.For(language);
            CompositionIssue issue = new(code, "Engine diagnostic.");
            FirmwareInspectionSnapshot first = MessageInspection(issue, "tp-a-input", a);
            FirmwareInspectionSnapshot second = MessageInspection(issue, "tp-b-input", b);
            bool pair = code != "firmware-config.chip-count-required";
            MergeIssueProjection projection = new();
            projection.PublishFindings(pair ? [("a.bin", first), ("b.bin", second)] : [("a.bin", first)],
                text, static id => id, [issue], selectedTopology: "Single IC");
            IssueListItem item = Assert.Single(projection.Model!.Issues);
            IssueMessage message = Assert.IsType<IssueMessage>(item.Message);
            Assert.Equal(text.Get(key), item.Sentence);
            Assert.Equal(text.Get(key + "Action"), message.Action);
            string expected = "a.bin: " + text.FormatInvariant(factsKey, a);
            if (pair) { expected += Environment.NewLine + "b.bin: " + text.FormatInvariant(factsKey, b); }
            if (code == "AB_TP_TOPOLOGY_SELECTION_MISMATCH")
            {
                expected += Environment.NewLine + text.FormatInvariant("AbSelectedTopologyFacts", "Single IC");
            }
            Assert.Equal(expected, message.ValueSentence);
            Assert.Contains("a.bin · tp-a-input " + MergeIssueText.SourceRange(new ByteRange(0x17, 1), text), message.LocationText, StringComparison.Ordinal);
            Assert.Equal(pair ? 2 : 1, item.HexLocations.Count);
            Assert.DoesNotContain(issue.Message, message.Tooltip, StringComparison.Ordinal);
        }
    }

    /// <summary>No capture or unreadable count adds a guessed value or a guessed source range.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbMessagesWithoutReadableEvidenceOmitValues(bool unreadable)
    {
        string code = unreadable ? "firmware-config.chip-count-unreadable" : "firmware-config.chip-count-required";
        CompositionIssue issue = new(code, "Engine diagnostic.");
        FirmwareInspectionSnapshot inspection = MessageInspection(issue, "tp-a-input", 0) with { Capture = null };
        if (unreadable)
        {
            inspection = inspection with
            {
                AuthoringCompilationFindings = [CompiledInputArtifactInspectionFinding.FromIssue(issue, "tp-a-input", "tp-a-input")],
            };
        }
        MergeIssueProjection projection = new();
        projection.PublishFindings([("a.bin", inspection)], ShellTextResources.For(ShellLanguage.English), static id => id, [issue]);
        IssueMessage message = Assert.Single(projection.Model!.Issues).Message!;
        Assert.Null(message.ValueSentence);
        Assert.Null(message.LocationText);
        Assert.NotEmpty(message.Action);
    }

    /// <summary>A short LDC destination uses the DP capture even when the longer TP has the same file name.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LdcShortDpMessageUsesOnlyTheDpCapture(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CompositionIssue issue = new("STANDARD_LDC_DP_TOO_SHORT", "Engine diagnostic.", "dp-input", arguments: LdcMessageArguments);
        FirmwareInspectionSnapshot dp = MessageInspection(issue, "dp-input", 0);
        FirmwareInspectionSnapshot tp = MessageInspection(issue, "tp-input", 0);
        byte[] longer = new byte[64];
        FileStamp stamp = FileStamp.FromBytes(longer);
        tp = tp with { FileStamp = stamp, Capture = new(stamp, longer) };
        MergeIssueProjection projection = new();
        projection.PublishFindings([("input.bin", tp), ("input.bin", dp)], text, static id => id, [issue],
            inputForSpace: space => space == "dp-input" ? ("input.bin", dp) : null);
        IssueMessage message = Assert.Single(projection.Model!.Issues).Message!;
        Assert.Equal(text.Get("StandardLdcDpTooShort"), message.Headline);
        Assert.Equal(text.FormatInvariant("StandardLdcDpFacts", "NT51951", "0x5E000", 32), message.ValueSentence);
        Assert.Equal("input.bin · dp-input", message.LocationText);
        Assert.Equal(text.Get("StandardLdcDpTooShortAction"), message.Action);
    }

    /// <summary>TP SVN anomalies render owner-decoded flags or the missing stamp, with their exact source range.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TpSvnMessagesShowObservedStampAndExpectedFlags(bool chinese, bool missing)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        byte[] raw = missing ? new byte[4] : [0x81, 0x12, 0x34, 0x56];
        TpSvnObservation observation = new("tp-svn", new FirmwareAddressedRange("tp-input", new ByteRange(0x24, 4)), raw);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], tpSvn: [new(Identity, "tp", observation)]);
        MergeIssueProjection projection = new();
        projection.Publish(snapshot, text, static _ => "TP BIN", fileName: static _ => "tp.bin");
        IssueMessage message = Assert.Single(projection.Model!.Issues).Message!;
        Assert.Equal(text.Get(missing ? "MergeIssueTpSvnNotStamped" : "MergeIssueTpSvnUndefinedFlags"), message.Headline);
        Assert.Equal(missing ? text.Get("MergeIssueTpSvnNotStampedFacts")
            : text.FormatInvariant("MergeIssueTpSvnFlagsFacts", 0x81, 1), message.ValueSentence);
        Assert.Contains("tp.bin", message.LocationText, StringComparison.Ordinal);
        Assert.Contains("tp-input " + MergeIssueText.SourceRange(new ByteRange(0x24, 4), text), message.LocationText, StringComparison.Ordinal);
        Assert.Equal(text.Get("MergeIssueTpSvnAction"), message.Action);
    }

    /// <summary>Output naming keeps token diagnostics in details and supplies a localized next step without a guessed range.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutputNameMessageOmitsUnavailableValues(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CompositionIssue issue = new("output-naming.metadata-unknown", "Engine diagnostic.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [],
            naming: new(Identity, new CompositionOutputNamePreview("output.bin", null, [issue])));
        MergeIssueProjection projection = new();
        projection.Publish(snapshot, text);
        IssueMessage message = Assert.Single(projection.Model!.Issues).Message!;
        Assert.Equal(text.Get("MergeIssueOutputName"), message.Headline);
        Assert.Equal(text.Get("MergeIssueOutputNameAction"), message.Action);
        Assert.Null(message.ValueSentence);
        Assert.Null(message.LocationText);
        Assert.Equal(issue.Code, message.Code);
    }

    /// <summary>System rows reuse the five existing localized diagnostics and keep codes outside their sentences.</summary>
    [Theory]
    [InlineData(SystemDiagnosticCodes.CapabilityCatalogUnavailable)]
    [InlineData(SystemDiagnosticCodes.CapabilityCatalogLastKnownGood)]
    [InlineData(SystemDiagnosticCodes.PrebuiltCatalogUnused)]
    [InlineData(SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable)]
    [InlineData(SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood)]
    public void SystemMessagesReuseLocalizedDiagnosticAndRemedy(string code)
    {
        foreach (ShellLanguage language in MessageLanguages)
        {
            ShellTextResources text = ShellTextResources.For(language);
            ActionableSystemDiagnostic diagnostic = new(code, SystemDiagnosticCategory.CapabilityCatalog,
                SystemDiagnosticSeverity.Blocking, "Engine diagnostic.", "Engine action.");
            CompositionIssueCauseRef cause = new(CompositionIssueSource.SystemDiagnostic, code, "system");
            CompositionIssueOccurrence occurrence = new(new(Identity, cause), CompositionIssueSeverity.Error,
                [new(cause, CompositionIssueSeverity.Error, new CompositionIssueSystemDetail(diagnostic), [])], null);
            IssueListItem item = MergeIssueText.Format("system", [occurrence], text, null);
            IssueMessage message = Assert.IsType<IssueMessage>(item.Message);
            string expected = text.GetSystemDiagnosticMessage(diagnostic);
            string separator = language == ShellLanguage.English ? " " : string.Empty;
            Assert.Equal(expected, message.Headline + separator + message.Action);
            Assert.Equal(message.Headline, item.Sentence);
            Assert.DoesNotContain(code, message.Headline, StringComparison.Ordinal);
            Assert.DoesNotContain("Engine", message.Tooltip, StringComparison.Ordinal);
            Assert.Null(message.ValueSentence);
            Assert.Null(message.LocationText);
            Assert.Equal(code, message.Code);
        }
    }

    /// <summary>Unknown input help uses a problem headline, observed lengths and the existing typed next action.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FallbackInputMessagesShowLengthsIgnoredRangeAndNextAction(bool chinese, bool error)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string severity = error ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning;
        CompiledInputArtifactInspectionNextAction action = error
            ? CompiledInputArtifactInspectionNextAction.SelectCompatibleInput
            : CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes;
        string hash = new('a', 64);
        CompiledInputArtifactInspectionResult inspection = new("input-space", "input", error ? 2 : 6, hash,
            4, MessageExpectedLengths, new ByteRange(0, error ? 2 : 4), hash, error ? null : new ByteRange(4, 2),
            error ? CompiledInputArtifactInspectionSeverity.Blocking : CompiledInputArtifactInspectionSeverity.Warning,
            "future.input-finding", error, action);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, inspection.IssueCode, "input");
        CompositionIssueOccurrence occurrence = new(new(Identity, cause), severity,
            [new(cause, severity, new CompositionIssueInputDetail(inspection, action),
                [new("input-space", "input", sourceRange: error ? new ByteRange(0, 4) : new ByteRange(4, 2))])], null);
        IssueListItem item = MergeIssueText.Format("input", [occurrence], text, static _ => "Input", fileName: static _ => "input.bin");
        IssueMessage message = Assert.IsType<IssueMessage>(item.Message);
        Assert.Equal(text.Get(error ? "MergeIssueInputError" : "MergeIssueInputWarning"), item.Sentence);
        string facts = text.FormatInvariant("MergeIssueInputFacts", error ? 2 : 6, 4);
        if (!error) { facts += " " + text.FormatInvariant("MergeIssueIgnoredFacts", "[0x4, 0x6)"); }
        Assert.Equal(facts, message.ValueSentence);
        Assert.Equal("input.bin · input-space " + MergeIssueText.SourceRange(error ? new ByteRange(0, 4) : new ByteRange(4, 2), text), message.LocationText);
        Assert.Equal(text.Get(error ? "InputActionSelectCompatibleInput" : "InputActionReviewIgnoredTrailingBytes"), message.Action);
        Assert.Equal(inspection.IssueCode, message.Code);
    }

    /// <summary>Pre-compilation fallback findings retain their file, exact source range and observed length facts.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void FallbackFindingMessagesKeepFileRangeAndTypedAction(bool chinese, bool error, bool noAction)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string severity = error ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning;
        CompiledInputArtifactInspectionFinding finding = new(new("input", "input-space", "future.input-finding", new ByteRange(4, 2), null),
            severity, noAction ? CompiledInputArtifactInspectionNextAction.None : CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
            new InputDiagnosticEvidence("input-space", 6, 4, new ByteRange(4, 2), null));
        FirmwareInspectionSnapshot inspection = new(null, null, null, null, null, null)
        {
            AuthoringCompilationFindings = [finding],
        };
        MergeIssueProjection projection = new();
        projection.PublishFindings([("input.bin", inspection)], text, static _ => "Input");
        IssueMessage message = Assert.Single(projection.Model!.Issues).Message!;
        string key = error ? "MergeIssueInputError" : "MergeIssueInputWarning";
        Assert.Equal(text.Get(key), message.Headline);
        Assert.Equal(text.FormatInvariant("MergeIssueInputFacts", 6, 4), message.ValueSentence);
        Assert.Equal("input.bin · input-space " + MergeIssueText.SourceRange(new ByteRange(4, 2), text), message.LocationText);
        Assert.Equal(text.Get(noAction ? key + "Action" : "InputActionSelectCompatibleInput"), message.Action);
        Assert.Equal(finding.Identity.IssueCode, message.Code);
    }

    private static readonly string[] MessageMappingPair = ["first", "second"];
    private static readonly string[] MessageSingleMapping = ["first"];
    private static readonly string[] LdcMessageArguments = ["NT51951", "0x5E000"];
    private static readonly long[] MessageSlotLengths = [2, 4];
    private static readonly long[] MessageExpectedLengths = [4];
    private static readonly ShellLanguage[] MessageLanguages = [ShellLanguage.English, ShellLanguage.ChineseTraditional];

    private static string InputName(string id)
    {
        return id == "first" ? "Input 1" : "Input 2";
    }

    private static GeneralAuthoringAdmissionResult MessageAdmission(string code, bool interval = false)
    {
        GeneralMappingDraftState draft = new([
            new("first", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File("first.bin"), new ByteRange(4, 8),
                "output-image", new ByteRange(10, 8), OverlapPolicy.Reject, 1, "Message fixture."),
            new("second", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File("second.bin"), new ByteRange(0, 4),
                "output-image", new ByteRange(14, 4), OverlapPolicy.Reject, 1, "Message fixture."),
        ]);
        bool intersection = code == GeneralAuthoringIssueCodes.TargetIntersection;
        GeneralResourceLimits limits = new(1, 8, 8, 64,
            [new(code == GeneralAuthoringIssueCodes.TrustedParentSlotMissing ? "second" : "first", 2, 4,
                interval ? null : MessageSlotLengths)]);
        bool global = code is GeneralAuthoringIssueCodes.MappingCountExceeded or GeneralAuthoringIssueCodes.TotalWriteBytesExceeded or
            GeneralAuthoringIssueCodes.TotalWriteBytesOverflow or GeneralAuthoringIssueCodes.EffectiveLimitsEmpty;
        GeneralAuthoringAdmissionIssue issue = new(code, code, "Engine diagnostic.",
            intersection ? MessageMappingPair : global ? [] : MessageSingleMapping,
            intersection ? new ByteRange(14, 4) : null, global || intersection ? null : "first");
        return new(draft, "parent", null, code == GeneralAuthoringIssueCodes.EffectiveLimitsEmpty ? null : limits,
            [new("first", 10), new("second", 4)], [], [issue]);
    }

    private static FirmwareInspectionSnapshot MessageInspection(CompositionIssue issue, string space, byte value)
    {
        byte[] bytes = new byte[32];
        bytes[0x17] = value;
        FileStamp stamp = FileStamp.FromBytes(bytes);
        CompiledInputArtifactInspectionFinding finding = CompiledInputArtifactInspectionFinding.FromIssue(issue, space, space,
            new InputDiagnosticEvidence(space, null, null, new ByteRange(0x17, 1), null));
        return new(null, null, null, null, null, null)
        {
            FileStamp = stamp,
            Capture = new(stamp, bytes),
            AuthoringCompilationIssues = [issue],
            AuthoringCompilationFindings = [finding],
        };
    }
}
