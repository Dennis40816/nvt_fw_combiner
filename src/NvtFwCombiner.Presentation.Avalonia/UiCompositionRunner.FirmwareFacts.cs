using NvtFwCombiner.Application.MemoryLayout;
using System.Globalization;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal static partial class UiCompositionRunner
{
    /// <summary>Gets compact firmware facts from one already-read inspection snapshot.</summary>
    internal static IReadOnlyList<FirmwareSlotFactViewModel> GetFirmwareSlotFacts(
        FirmwareInspectionSnapshot inspection,
        bool includeBaseFacts = false,
        ShellTextResources? text = null,
        bool includeTpVersion = true, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        text ??= ShellTextResources.For(ShellLanguage.English);
        IReadOnlyList<FirmwareSlotFactViewModel> facts = GetFirmwareSlotFactsBeforeFooter(
            inspection, includeBaseFacts, text, includeTpVersion, fileName);
        return includeBaseFacts && inspection.CtrlRamBaseInspection is { VendorFooterFields: { } footer, VendorFooter: { } recognized }
            ? [.. facts, .. CreateFooterFacts(footer, recognized.Intent.Algorithm, text, fileName)]
            : facts;
    }

    /// <summary>Appends the footer found in one Merge input, whatever the output footer choice is.</summary>
    internal static IReadOnlyList<FirmwareSlotFactViewModel> WithInputFooterFacts(
        IReadOnlyList<FirmwareSlotFactViewModel> facts, FirmwareInspectionSnapshot inspection, ShellTextResources text, string? fileName)
    {
        return inspection.InputSlotStatus?.Inspection is { FooterFields: { } footer, ReferenceFooter: { } recognized }
            ? [.. facts, .. CreateFooterFacts(footer, recognized.Algorithm, text, fileName)] : facts;
    }

    // Q304: every declared INX footer field of an input is shown, as stored.
    internal static FirmwareSlotFactViewModel[] CreateFooterFacts(VendorFooterParseResult footer, string algorithm, ShellTextResources text, string? fileName)
    {
        bool unsupported = footer.State == VendorFooterParseState.NotSupported;
        string method = FormattableString.Invariant($"0x{footer.MethodCode:X}");
        return
        [
            // An unsupported method shows its stored code only (N-107 board, panel C).
            new(text.FirmwareFooterMethodLabel,
                unsupported ? method : $"{method} {algorithm}",
                unsupported ? FirmwareSlotFactState.Warning : FirmwareSlotFactState.Ordinary,
                unsupported ? text.FirmwareSlotWarningLabel : null,
                unsupported ? text.FirmwareSlotFactDetail("FirmwareFooterNotSupportedLabel",
                    ShellTextResources.FileFacts(fileName, $"{text.FirmwareFooterMethodLabel} {method}")) : null),
            new(text.FirmwareFooterDateLabel, FormattableString.Invariant($"{footer.Date:yyyy-MM-dd}")),
            new(text.FirmwareFooterTimeLabel, FormattableString.Invariant($"{footer.Time:HH:mm:ss}")),
            new(text.FirmwareFooterValueLabel, "0x" + new FirmwareMetadataBytes(
                footer.Fields.Single(static field => field.Name == "Value").RawBytes.Span).Hex.ToUpperInvariant()),
        ];
    }

    private static IReadOnlyList<FirmwareSlotFactViewModel> GetFirmwareSlotFactsBeforeFooter(
        FirmwareInspectionSnapshot inspection, bool includeBaseFacts, ShellTextResources text, bool includeTpVersion, string? fileName)
    {
        if (includeBaseFacts && inspection.CtrlRamBaseInspection is { Kind: CtrlRamBaseKind.AbFlash } ab)
        {
            return GetAbBaseFacts(ab.Banks, text, inspection.ShowEventBufferNames, inspection.ShowTpSvn, fileName);
        }

        FirmwareConfigMetadataSnapshot? metadata = inspection.FirmwareConfig;
        IReadOnlyList<FirmwareSlotFactViewModel> dpFacts = includeBaseFacts
            ? GetDpFirmwareSlotFacts(inspection, text, FirmwareSlotFactPriority.Details, fileName)
            : [];
        // Decision 36: the parsed TP code stamp never depends on FWConfig; the other facts keep their conditions.
        FirmwareSlotFactViewModel? tpSvnFact = inspection.ShowTpSvn && inspection.StandardTpSvn is { } tpSvn ? CreateTpSvnFact(tpSvn, text, fileName: fileName) : null;
        if (metadata is null || (!metadata.IsFirmwareVersionBarValid && !includeBaseFacts && inspection.AbMergeFacts is null))
        {
            return tpSvnFact is null ? dpFacts : [tpSvnFact, .. dpFacts];
        }

        List<FirmwareSlotFactViewModel> facts = [];
        if (includeTpVersion)
        {
            facts.Add(new(
                "TP Version",
                FormattableString.Invariant($"T{metadata.FirmwareVersion:X2}-{metadata.FirmwareSubVersion:X2}"),
                metadata.IsFirmwareVersionBarValid ? FirmwareSlotFactState.Ordinary : FirmwareSlotFactState.Warning,
                metadata.IsFirmwareVersionBarValid ? null : text.FirmwareSlotWarningLabel,
                metadata.IsFirmwareVersionBarValid ? null : text.FirmwareSlotFactDetail("FirmwareSlotWarningFactDetail", fileName)));
        }
        facts.AddRange([
            new("PID", FormattableString.Invariant($"0x{metadata.ProjectId:X4}")),
            new("Common FW Version", metadata.CommonFwVersion),
            new("IC Count", FormattableString.Invariant($"{metadata.ChipNumber}"), priority: FirmwareSlotFactPriority.Details),
        ]);
        if (inspection.StandardEventBufferFormatVersion is byte raw)
        {
            facts.Add(CreateEventBufferFact(raw, inspection.StandardEventBufferDisplayName, text, showName: inspection.ShowEventBufferNames));
        }
        if (tpSvnFact is not null)
        {
            // Decision 40: the stamp follows Event Buffer Version when the other TP facts are shown.
            facts.Add(tpSvnFact);
        }
        return includeBaseFacts ? [.. facts, .. dpFacts] : facts;
    }

    /// <summary>
    /// Formats one TP SVN stamp as its raw four bytes with an always-present value icon (decisions 34, 36
    /// and 40): the information circle whose tooltip shows Flags and Revision, or the existing warning
    /// triangle whose tooltip first states the owner anomaly. The fact keeps ordinary styling.
    /// </summary>
    // Feature: NfcTpSvnDisplay
    internal static FirmwareSlotFactViewModel CreateTpSvnFact(
        TpSvnObservation tpSvn, ShellTextResources text, string label = "TP SVN", string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(tpSvn);
        ArgumentNullException.ThrowIfNull(text);
        IReadOnlyList<string> flagNames = TpSvnMetadataContract.GetFlagNames(tpSvn.Flags);
        FirmwareSlotFactNoteWarning[] warnings = tpSvn.Anomaly switch
        {
            TpSvnAnomaly.UndefinedFlagBits => [new(text.FirmwareSlotFactDetail("MergeIssueTpSvnUndefinedFlags",
                ShellTextResources.FileFacts(fileName, text.FormatInvariant("TpSvnUndefinedFlagBitsWarning", tpSvn.UndefinedFlagBits)), "MergeIssueTpSvnAction"))],
            TpSvnAnomaly.NotStamped => [new(text.FirmwareSlotFactDetail("MergeIssueTpSvnNotStamped",
                ShellTextResources.FileFacts(fileName, text.Get("TpSvnNotStampedWarning")), "MergeIssueTpSvnAction"))],
            TpSvnAnomaly.None => [],
            _ => throw new ArgumentOutOfRangeException(nameof(tpSvn), tpSvn.Anomaly, "Unknown TP SVN anomaly."),
        };
        return new FirmwareSlotFactViewModel(
            label,
            string.Join(' ', tpSvn.RawBytes.ToArray().Select(static value => value.ToString("X2", CultureInfo.InvariantCulture))),
            priority: FirmwareSlotFactPriority.Primary)
        {
            Note = new FirmwareSlotFactNote(
            [
                new(text.TpSvnFlagsLabel, flagNames.Count == 0 ? text.TpSvnNoFlagsValue : string.Join(", ", flagNames)),
                new(text.TpSvnRevisionLabel, tpSvn.RevisionDigits ?? text.TpSvnRevisionNotBcdValue),
            ], warnings),
        };
    }

    // Feature: NfcEventBufferNames
    internal static FirmwareSlotFactViewModel CreateEventBufferFact(
        byte? raw, string? displayName, ShellTextResources text, string? label = null, bool showName = true)
    {
        label ??= text.EventBufferVersionLabel;
        if (raw is not { } value)
        {
            return new(label, text.FirmwareFactNotProvidedLabel,
                stateDetail: text.FirmwareFactNotProvidedDetail, priority: FirmwareSlotFactPriority.Primary);
        }

        string name = displayName ?? text.FirmwareSlotUnknownValueLabel;
        name = name == "Common Event Buffer Format" ? "Common" : name.Replace('_', ' ');
        return new(label, showName ? FormattableString.Invariant($"{name} (0x{value:X2})") : FormattableString.Invariant($"0x{value:X2}"),
            priority: FirmwareSlotFactPriority.Primary);
    }

    private static List<FirmwareSlotFactViewModel> GetAbBaseFacts(
        IReadOnlyList<CtrlRamBaseBankInspection> banks, ShellTextResources text, bool showEventBufferNames, bool showTpSvn, string? fileName)
    {
        List<FirmwareSlotFactViewModel> facts = [];
        foreach (CtrlRamBaseBankInspection bank in banks)
        {
            string label = $"TP{BankLabel(bank)} Version";
            facts.Add(bank.TpVersion is { IsKnown: true } tp
                ? new(label, FormattableString.Invariant($"T{tp.Major:X2}-{tp.Minor:X2}"))
                : Unknown(label));
        }
        AddMetadata("PID", static metadata => FormattableString.Invariant($"0x{metadata.ProjectId:X4}"),
            static (a, b) => a.ProjectId == b.ProjectId);
        AddMetadata("Common FW Version", static metadata => metadata.CommonFwVersion,
            static (a, b) => a.CommonFwVersion == b.CommonFwVersion);
        AddMetadata("IC Count", static metadata => FormattableString.Invariant($"{metadata.ChipNumber}"),
            static (a, b) => a.ChipNumber == b.ChipNumber, FirmwareSlotFactPriority.Details);
        foreach (CtrlRamBaseBankInspection bank in banks)
        {
            facts.Add(CreateEventBufferFact(bank.EventBufferFormatVersion, bank.EventBufferDisplayName, text,
                $"{text.EventBufferVersionLabel} ({BankLabel(bank)})", showEventBufferNames));
        }
        foreach (CtrlRamBaseBankInspection bank in banks)
        {
            if (showTpSvn && bank.TpSvn is { } tpSvn)
            {
                // Decision 40: each bank code's stamp, on the row after Event Buffer Version (A)/(B).
                facts.Add(CreateTpSvnFact(tpSvn, text, $"TP SVN ({BankLabel(bank)})", fileName));
            }
        }
        foreach (CtrlRamBaseBankInspection bank in banks)
        {
            string bankLabel = $"DP{BankLabel(bank)}";
            if (bank.DpVersion is { IsKnown: true } dp)
            {
                facts.Add(new($"{bankLabel} Version", DpVersionMetadata.FormatDisplayValue(
                    FormattableString.Invariant($"{dp.Major:X2}{dp.Minor:X2}")), priority: FirmwareSlotFactPriority.Details));
                facts.Add(new($"{bankLabel} Jira Index", JiraIndexDisplay.Format(dp.TrackerId),
                    priority: FirmwareSlotFactPriority.Details));
            }
            else
            {
                facts.Add(Unknown($"{bankLabel} Version", FirmwareSlotFactPriority.Details));
            }
        }
        foreach (CtrlRamBaseBankInspection bank in banks)
        {
            facts.Add(new(text.GetCtrlRamBaseBankRangeLabel(BankLabel(bank)),
                text.GetCtrlRamBaseReferenceRangeValue(FormattableString.Invariant(
                    $"[0x{bank.Range.Start:X5},0x{bank.Range.EndExclusive:X5})")),
                priority: FirmwareSlotFactPriority.Details));
        }
        return facts;

        static string BankLabel(CtrlRamBaseBankInspection bank)
        {
            return bank.BankId == "a-bank" ? "A" : "B";
        }

        FirmwareSlotFactViewModel Unknown(string label, FirmwareSlotFactPriority priority = FirmwareSlotFactPriority.Primary)
        {
            return new(label, text.FirmwareSlotUnknownValueLabel, FirmwareSlotFactState.Unknown,
                text.FirmwareSlotUnknownValueLabel, text.FirmwareSlotFactDetail("FirmwareSlotUnknownFactDetail", fileName), priority);
        }

        void AddMetadata(string label, Func<FirmwareConfigMetadataSnapshot, string> value,
            Func<FirmwareConfigMetadataSnapshot, FirmwareConfigMetadataSnapshot, bool> same,
            FirmwareSlotFactPriority priority = FirmwareSlotFactPriority.Primary)
        {
            if (banks.Count == 2 && banks[0].FirmwareConfig is { } a && banks[1].FirmwareConfig is { } b && same(a, b))
            {
                facts.Add(new($"{label} (A/B)", value(a), priority: priority));
                return;
            }
            foreach (CtrlRamBaseBankInspection bank in banks)
            {
                string bankLabel = $"{label} ({BankLabel(bank)})";
                facts.Add(bank.FirmwareConfig is { } metadata ? new(bankLabel, value(metadata), priority: priority) : Unknown(bankLabel, priority));
            }
        }
    }

    /// <summary>Gets compact DP facts from one already-read inspection snapshot.</summary>
    internal static IReadOnlyList<FirmwareSlotFactViewModel> GetDpFirmwareSlotFacts(
        FirmwareInspectionSnapshot inspection,
        ShellTextResources? text = null,
        FirmwareSlotFactPriority priority = FirmwareSlotFactPriority.Primary, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        text ??= ShellTextResources.For(ShellLanguage.English);

        if (inspection.ArtifactClassification?.IsDpMetadataApplicable != true)
        {
            return [];
        }

        DpVersionMetadata? legacyMetadata = inspection.DpVersion;
        CmiDpCodeMetadata? cmiMetadata = inspection.CmiDpCode;
        if (legacyMetadata is null && cmiMetadata is null)
        {
            if (StringComparer.Ordinal.Equals(
                    inspection.DpMetadataPrerequisite?.ArtifactBindingId,
                    CompositionAddressSpaceIds.TpInput))
            {
                (string label, string detail) = PrerequisiteReasonText.ForDpVersionField(
                    text, inspection.DpMetadataPrerequisite.FieldId, "TP BIN") ??
                    text.GetPendingInputText(MemoryArtifactKind.Tp, "TP BIN");
                return
                [
                    new FirmwareSlotFactViewModel(
                        "DP Version",
                        label,
                        FirmwareSlotFactState.PendingInput,
                        text.WaitingForRequiredInputsLabel,
                        detail, priority),
                ];
            }

            return
            [
                new FirmwareSlotFactViewModel(
                    "DP Version",
                    text.FirmwareSlotUnknownValueLabel,
                    FirmwareSlotFactState.Unknown,
                    text.FirmwareSlotUnknownValueLabel,
                    text.FirmwareSlotFactDetail("FirmwareSlotUnknownFactDetail", fileName), priority),
            ];
        }

        string dpVersion = legacyMetadata is DpVersionMetadata legacy
            ? legacy.DisplayValue
            : DpVersionMetadata.FormatDisplayValue(cmiMetadata!.Value.VersionToken);
        List<FirmwareSlotFactViewModel> facts = [new FirmwareSlotFactViewModel("DP Version", dpVersion, priority: priority)];
        if (cmiMetadata is CmiDpCodeMetadata cmi)
        {
            facts.Add(new FirmwareSlotFactViewModel("Jira Index", JiraIndexDisplay.Format(cmi.JiraNumber), priority: priority));
        }

        return facts;
    }
}
