// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private const string PartialBankCountMismatchPrefix = "partial native count or marker mismatch: ";

    private static IcBankProcessing AdmitBankReplaceSteps(IcRuleSelection selection)
    {
        IcBankProcessing[] a = [.. selection.Layout.BankProcessing.Where(static item => item.Bank == "a-bank")];
        IcBankProcessing[] b = [.. selection.Layout.BankProcessing.Where(static item => item.Bank == "b-bank")];
        if (selection.Layout.BankProcessing.Length != 2 || a is not [IcBankProcessing first] ||
            b is not [IcBankProcessing second] || !first.AddressRebases.IsEmpty || first.Finalize is not null)
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "unique A/B bank-local declarations");
        }

        bool partial = selection.Layout.BankFinalization == BankReferenceFinalizationKind.RunAbHeaderProcessor;
        if (!selection.Plan.Steps.IsEmpty || (!partial &&
            (!selection.Plan.Pre.IsEmpty || !selection.Plan.Post.IsEmpty)))
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, "undeclared bank outer operations");
        }

        bool invalidStaging = partial &&
            (selection.Plan.Pre is not [IcStep
            {
                Kind: IcStepKind.Initialize,
                InitializeTargetSpace: "ab-combiner-work",
                Initial: { Kind: IcInitialKind.Blank, Fill: 0 } initializer
            } initial] ||
             initializer.Length != new IcExtent(null, "ab-combiner-work-length", null) ||
             initializer.Root is not null || initializer.SizeWithoutSource is not null ||
             !selection.Layout.Extents.TryGetValue("ab-combiner-work-length", out long extent) || extent != selection.Layout.Size.Length ||
             !IcRuleSelector.Matches(initial.When, selection.Facts, initial.Mark) ||
             (second.Finalize is null && !selection.Plan.Post.IsEmpty));
        return invalidStaging
            ? throw selection.Error(IcFileErrorCode.UnsupportedPlan, "partial bank outer staging contract")
            : second;
    }

    private static ImmutableArray<(bool Restore, ByteRange LocalRange)> BankRebases(
        IcRuleSelection selection, IcBankProcessing processing, long localCapacity, IcRegion b)
    {
        if (processing.AddressRebases.Length != 3)
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "three unique B-bank address rebases");
        }

        ImmutableArray<(bool Restore, ByteRange LocalRange)>.Builder rebases =
            ImmutableArray.CreateBuilder<(bool Restore, ByteRange LocalRange)>();
        HashSet<long> fields = [];
        foreach (IcAddressRebase rebase in processing.AddressRebases)
        {
            IcAddressedRange stored = IcRuleRanges.Resolve(selection.Layout, rebase.StoredAt);
            if (stored.Space != CompositionAddressSpaceIds.OutputImage || !b.Range.Contains(stored.Range) ||
                stored.Range.Length != sizeof(uint) || rebase.ImageBase != b.Range.Start || rebase.LocalBase != 0 ||
                !fields.Add(stored.Range.Start))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "B-bank address rebase");
            }

            ByteRange localRange = new(checked(stored.Range.Start - b.Range.Start), stored.Range.Length);
            if (localRange.EndExclusive > localCapacity)
            {
                throw selection.Error(IcFileErrorCode.RegionOutsideParent, "bank-local prefix address field");
            }

            rebases.Add((rebase.Restore, localRange));
        }

        return rebases.ToImmutable();
    }

    private static ImmutableArray<(bool Restore, ByteRange LocalRange)> ValidateBankReplaceReference(
        IcRuleSelection selection, IcRuleSelection local, IcBankProcessing processing,
        FirmwareArtifactPayload reference, int count, Dictionary<string, IcRegion> views, out bool hasTrustedShape)
    {
        hasTrustedShape = false;
        long capacity = local.Layout.Size.Length!.Value;
        long delta = views["b-bank"].Range.Start;
        ImmutableArray<(bool Restore, ByteRange LocalRange)> rebases = BankRebases(selection, processing, capacity, views["b-bank"]);
        if (selection.Layout.BankFinalization == BankReferenceFinalizationKind.RestoreAddresses)
        {
            (IcLocatedField header, ByteRange headerRange) = BankReplaceHeader(selection, views["a-bank"]);
            (IcLocatedField bHeader, ByteRange bHeaderRange) = BankReplaceHeader(selection, views["b-bank"]);
            if (bHeaderRange != new ByteRange(checked(delta + headerRange.Start), headerRange.Length))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "bank Header relative locator");
            }

            _ = ValidateRuleBankAddress(selection, reference, header, bHeader, headerRange, "ilm-start-address-in-bin", "ilm-size",
                TpFlashHeaderFieldSubject.Ilm, capacity, delta, rebases);
            _ = ValidateRuleBankAddress(selection, reference, header, bHeader, headerRange, "dlm-start-address-in-bin", "dlm-size",
                TpFlashHeaderFieldSubject.Dlm, capacity, delta, rebases);
            ByteRange diff = ValidateRuleBankAddress(selection, reference, header, bHeader, headerRange,
                "dlm-diff-start-address-in-bin", "dlm-diff-size", TpFlashHeaderFieldSubject.DlmDifference, capacity, delta, rebases);
            Dictionary<string, ByteRange> regions = local.Layout.Regions.Values.Where(static region => region.Origin == "map")
                .ToDictionary(static region => region.Id, static region => region.Range, StringComparer.Ordinal);
            if (regions.TryGetValue("header-dlm-crc-offset7128-offset7144", out ByteRange crc))
            {
                regions.Add("header-dlm-crc-7128-7144", crc);
            }

            string? tpCodeRegion = selection.Layout.Banks.FirstOrDefault(static bank => bank.Id == "a-bank")?.TpCodeRegion;
            if (tpCodeRegion is null || !selection.Layout.Regions.TryGetValue(tpCodeRegion, out IcRegion? tp) ||
                !regions.ContainsKey("fw-config-source"))
            {
                throw selection.Error(IcFileErrorCode.MissingFact, "bank-local native input regions");
            }

            BankReferenceAdmission.ValidateBankNativeInputs(tp.Range.Start, regions, reference, diff, capacity, delta, count);
            hasTrustedShape = true;
            return rebases;
        }

        ByteRange[] restores = [.. rebases.Where(static item => item.Restore).Select(static item => item.LocalRange)];
        ByteRange[] fields = [.. rebases.Where(static item => !item.Restore).Select(static item => item.LocalRange)];
        if (restores is not [ByteRange diffField] || fields.Length != 2 ||
            !local.Layout.Regions.TryGetValue("flash-image", out IcRegion? flash) ||
            !local.Layout.Regions.TryGetValue("fw-config-source", out IcRegion? source) ||
            !local.Layout.Regions.TryGetValue("fw-config-backup", out IcRegion? backup) ||
            source.Space != flash.Space || backup.Space != flash.Space ||
            !BankReferenceAdmission.HasPartialBankFirmwareConfig(source.Range, backup.Range) ||
            !flash.Range.Contains(source.Range) || !flash.Range.Contains(backup.Range) ||
            flash.Range.Start != 0 || flash.Range.EndExclusive > capacity)
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, "partial bank-local native contract");
        }

        BankReferenceAdmission.ValidatePartialBankReference(reference, delta, fields, diffField, flash.Range);
        hasTrustedShape = true;
        // Only the declared exact-marker envelope is admitted; scalar decoding remains Domain-owned.
        foreach (string bank in ReadPartialBankCounts(selection, local, reference, views, count)
            .Where(pair => pair.Value != count).Select(static pair => pair.Key))
        {
            throw selection.Error(IcFileErrorCode.InvalidCompilation, PartialBankCountMismatchPrefix + bank);
        }
        return rebases;
    }

    private static Dictionary<string, int> ReadPartialBankCounts(IcRuleSelection selection, IcRuleSelection local,
        FirmwareArtifactPayload reference, Dictionary<string, IcRegion> views, int expected)
    {
        IcLocatedField[] envelopes = [.. local.Layout.Fields.Where(static item =>
            item.Resolved.Fields.Any(static field => field.Id == "chip-count"))];
        if (expected is < 1 or > 2 || envelopes is not [IcLocatedField envelope] ||
            envelope.Resolved.Kind != "structure" || envelope.Resolved.At is not IcLocator.Marker { Space: CompositionAddressSpaceIds.ReferenceBase, Match: "unique" } marker ||
            marker.MatchCount is not null || !local.Layout.Regions.TryGetValue(marker.Within, out IcRegion? within))
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "unique declared partial native-count envelope");
        }

        IcAddressedRange search = IcRuleRanges.Resolve(local.Layout, marker.Search);
        ByteRange result = new(checked(search.Range.Start + marker.Offset), marker.Length);
        IcMetadataField[] fields = [.. envelope.Resolved.Fields.Where(static field => field.Id == "chip-count")];
        if (search.Space != CompositionAddressSpaceIds.ReferenceBase || search.Range.Length != marker.Bytes.Length ||
            !marker.Bytes.AsSpan().SequenceEqual(FirmwareNvtEndFlag.MarkerBytes) ||
            marker.Offset != FirmwareNvtEndFlag.BackupStartOffsetFromMarker ||
            marker.Length != checked(-FirmwareNvtEndFlag.BackupStartOffsetFromMarker + FirmwareNvtEndFlag.MarkerBytes.Length) ||
            !within.Range.Contains(search.Range) || !within.Range.Contains(result) ||
            fields is not [IcMetadataField { Kind: "scalar", At: IcLocator.Range location } field] ||
            OptionalText(field.Declaration, "decoder") != "u8le")
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, "partial native count requires an exact marker envelope and u8le field");
        }

        IcAddressedRange countLocation = IcRuleRanges.Resolve(local.Layout, location.Endpoint);
        if (countLocation.Space != envelope.Id || countLocation.Range.Length != 1 || countLocation.Range.EndExclusive > result.Length)
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "partial native-count field");
        }

        FirmwareMetadataField decoder = new(field.Id, countLocation.Range.Start, 1,
            FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian);
        FirmwareMetadataStructure[] structures = [.. IcMetadataProjector.Project(local.Layout).Structures];
        Dictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (IcRegion bank in views.Values)
        {
            IcBank declaredBank = selection.Layout.Banks.First(item => item.Id == bank.Id);
            IcRegion tp = selection.Layout.Regions[declaredBank.TpCodeRegion!];
            FirmwareAddressedRange touchRange = new(within.Space,
                new ByteRange(checked(tp.Range.Start - declaredBank.Start), tp.Range.Length));
            FirmwareNvtEndFlag? declaration = FirmwareNvtEndFlag.FromStructures(structures, touchRange: touchRange);
            FirmwareNvtEndFlagResolution endFlag = declaration is null
                ? FirmwareNvtEndFlagResolution.Unresolved : FirmwareNvtEndFlagResolution.Declared(declaration);
            ReadOnlySpan<byte> bankBytes = reference.Bytes.Slice(checked((int)bank.Range.Start), checked((int)bank.Range.Length));
            long? found = FirmwareNvtEndFlag.Locate(bankBytes, endFlag, out _, out bool usedFallback);
            if (usedFallback)
            {
                throw selection.Error(IcFileErrorCode.UnsupportedPlan, FirmwareNvtEndFlag.FallbackWriteRefusalCode);
            }
            int countStart = checked((int)((found ?? search.Range.Start) + marker.Offset + countLocation.Range.Start));
            if (found is null ||
                !decoder.TryDecode(bankBytes.Slice(countStart, 1), out FirmwareMetadataValue? value) ||
                value.UnsignedIntegerValue is not { } nativeCount)
            {
                throw selection.Error(IcFileErrorCode.InvalidCompilation, PartialBankCountMismatchPrefix + bank.Id);
            }
            counts.Add(bank.Id, BankReferenceAdmission.RequirePartialBankNativeCount(nativeCount));
        }
        return counts;
    }

    // Diagnostic only: this cannot admit a reference rejected by the bank inspector.
    internal static (CompositionIssue? Mismatch, bool MatchesExpected) InspectBankCounts(
        IcRuleCatalog catalog, IcRuleSelection selection, FirmwareArtifactPayload reference)
    {
        if (!selection.Facts.TryGetValue("ic-count", out IcFactValue? declaredCount))
        {
            return default;
        }
        try
        {
            int expected = checked((int)IcRuleSelector.ParseInteger(declaredCount));
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, reference);
            if (selection.Layout.BankFinalization == BankReferenceFinalizationKind.RestoreAddresses)
            {
                string? tpCodeRegion = selection.Layout.Banks.First(static bank => bank.Id == "a-bank").TpCodeRegion;
                if (tpCodeRegion is null || !selection.Layout.Regions.TryGetValue(tpCodeRegion, out IcRegion? tp))
                {
                    return default;
                }
                (byte countA, byte countB) = BankReferenceAdmission.ReadAbNativeCounts(reference, tp.Range.Start, views["b-bank"].Range.Start);
                return (BankReferenceAdmission.AbNativeCountMismatch(countA, countB), countA == expected && countB == expected);
            }
            IcRuleSelection local = SelectBankLocal(catalog, selection, "a-bank", IcNumberSelectionTokens.NumberSelectorTopology(expected));
            Dictionary<string, int> counts = ReadPartialBankCounts(selection, local, reference, views, expected);
            int a = counts["a-bank"];
            int b = counts["b-bank"];
            string? mismatch = BankReferenceAdmission.PartialAbNativeCountMismatch(a, b);
            return (mismatch is null ? null : new CompositionIssue(CompositionIssueCodes.BankReferenceInvalid, mismatch, CompositionSlotIds.ReplaceBase),
                a == expected && b == expected);
        }
        catch (Exception exception) when (exception is IcBindingException or ArgumentException or OverflowException)
        {
            // Keep the inspector's original refusal when the declared counts cannot be decoded.
            return default;
        }
    }

    /// <summary>The fields the bank Header selector can pick. It reads every layout field of the bank.</summary>
    internal static IcLocatedField[] BankReplaceHeaderCandidates(IcLayout layout, IcRegion bank)
    {
        return [.. layout.Fields.Where(field =>
            field.DefinitionId == "type-ab-tp-flash-header" && field.Resolved.Kind == "structure" &&
            field.Resolved.At is IcLocator.Range { Endpoint.Space: CompositionAddressSpaceIds.ReferenceBase } locator &&
            bank.Range.Contains(IcRuleRanges.Resolve(layout, locator.Endpoint).Range))];
    }

    private static (IcLocatedField Header, ByteRange Range) BankReplaceHeader(IcRuleSelection selection, IcRegion bank)
    {
        IcLocatedField[] headers = BankReplaceHeaderCandidates(selection.Layout, bank);
        return headers is [IcLocatedField { Resolved.At: IcLocator.Range range } header]
            ? (header, IcRuleRanges.Resolve(selection.Layout, range.Endpoint).Range)
            : throw selection.Error(IcFileErrorCode.MissingFact, "unique declared reference TP Flash Header: " + bank.Id);
    }

    private static ByteRange BankReplaceHeaderField(IcRuleSelection selection, IcLocatedField header, string id)
    {
        IcMetadataField[] fields = [.. header.Resolved.Fields.Where(field => field.Id == id)];
        if (fields is not [IcMetadataField { Kind: "scalar", At: IcLocator.Range locator } field])
        {
            throw selection.Error(IcFileErrorCode.MissingFact, header.Id + "/" + id);
        }

        IcAddressedRange location = IcRuleRanges.Resolve(selection.Layout, locator.Endpoint);
        return location.Space == header.Id && OptionalText(field.Declaration, "decoder") ==
            (location.Range.Length == sizeof(uint) ? "u32le" : "u16le")
            ? location.Range
            : throw selection.Error(IcFileErrorCode.InvalidField, "bank Header field address space/decoder: " + header.Id + "/" + id);
    }

    private static ByteRange ValidateRuleBankAddress(IcRuleSelection selection, FirmwareArtifactPayload reference,
        IcLocatedField header, IcLocatedField bHeader, ByteRange headerRange, string addressId, string sizeId, TpFlashHeaderFieldSubject subject,
        long capacity, long delta, ImmutableArray<(bool Restore, ByteRange LocalRange)> rebases)
    {
        ByteRange addressRange = BankReplaceHeaderField(selection, header, addressId);
        ByteRange sizeRange = BankReplaceHeaderField(selection, header, sizeId);
        if (BankReplaceHeaderField(selection, bHeader, addressId) != addressRange ||
            BankReplaceHeaderField(selection, bHeader, sizeId) != sizeRange)
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "bank Header field layouts differ: " + addressId + "/" + sizeId);
        }

        if (addressRange.EndExclusive > headerRange.Length || sizeRange.EndExclusive > headerRange.Length)
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "bank Header field outside declared structure");
        }

        addressRange = new ByteRange(checked(headerRange.Start + addressRange.Start), addressRange.Length);
        sizeRange = new ByteRange(checked(headerRange.Start + sizeRange.Start), sizeRange.Length);
        if (addressRange.Length != sizeof(uint) || sizeRange.EndExclusive > capacity || sizeRange.Length is not (2 or 4) ||
            !rebases.Any(item => item.LocalRange == addressRange))
        {
            throw selection.Error(IcFileErrorCode.InvalidField, addressId);
        }

        BankReferenceAdmission.ValidateBankAddress(reference, addressId, subject, addressRange, sizeRange, capacity, delta);
        return addressRange;
    }

    // Detection and execution share the same declared geometry and native-input admission.
    // Detection never compiles or invokes a processor.
    internal static IcFileResult<int> InspectBankReplaceReference(IcRuleCatalog catalog,
        IcRuleSelection selection, FirmwareArtifactPayload reference, out bool hasTrustedShape)
    {
        bool trusted = false;
        IcFileResult<int> result = Capture(selection, () =>
        {
            if (!selection.Facts.TryGetValue("ic-count", out IcFactValue? count))
            {
                throw selection.Error(IcFileErrorCode.MissingFact, "ic-count");
            }
            int expected = checked((int)IcRuleSelector.ParseInteger(count));
            IcBankProcessing processing = AdmitBankReplaceSteps(selection);
            if (selection.Layout.BankFinalization == BankReferenceFinalizationKind.RestoreAddresses)
            {
                BankReferenceAdmission.ValidateAbNativeCountViews(selection.Layout.Banks.Length,
                    reference.LengthBytes, selection.Layout.Size.Length!.Value);
            }
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, reference);
            AdmitBankViews(selection, views);
            IcRuleSelection local = SelectBankLocal(catalog, selection, "a-bank",
                IcNumberSelectionTokens.NumberSelectorTopology(expected));
            _ = ValidateBankReplaceReference(selection, local, processing, reference, expected, views, out trusted);
            return expected;
        });
        hasTrustedShape = trusted;
        return result;
    }
}
