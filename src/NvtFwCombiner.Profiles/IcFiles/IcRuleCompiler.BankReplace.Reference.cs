// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private const string PartialBankCountMismatchPrefix = "partial native count or marker mismatch: ";

    private static void AdmitBankReplaceSteps(IcRuleSelection selection)
    {
        IcBankProcessing[] a = [.. selection.Layout.BankProcessing.Where(static item => item.Bank == "a-bank")];
        IcBankProcessing[] b = [.. selection.Layout.BankProcessing.Where(static item => item.Bank == "b-bank")];
        if (selection.Layout.BankProcessing.Length != 2 || a is not [IcBankProcessing first] ||
            b is not [IcBankProcessing second] || !first.AddressRebases.IsEmpty || first.Finalize is not null)
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "unique A/B bank-local declarations");
        }

        if (!selection.Plan.Steps.IsEmpty || (second.AddressRebases.All(static item => item.Restore) &&
            (!selection.Plan.Pre.IsEmpty || !selection.Plan.Post.IsEmpty)))
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "undeclared bank outer operations");
        }

        if (second.AddressRebases.Any(static item => !item.Restore) &&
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
             (second.Finalize is null && !selection.Plan.Post.IsEmpty)))
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "partial bank outer staging contract");
        }
    }

    private static ImmutableArray<(IcAddressRebase Declaration, ByteRange LocalRange)> BankRebases(
        IcRuleSelection selection, long localCapacity, IcRegion b)
    {
        IcBankProcessing[] declarations = [.. selection.Layout.BankProcessing.Where(static item => item.Bank == "b-bank")];
        if (declarations is not [IcBankProcessing processing] || processing.AddressRebases.Length != 3)
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "three unique B-bank address rebases");
        }

        ImmutableArray<(IcAddressRebase Declaration, ByteRange LocalRange)>.Builder rebases =
            ImmutableArray.CreateBuilder<(IcAddressRebase Declaration, ByteRange LocalRange)>();
        HashSet<long> fields = [];
        foreach (IcAddressRebase rebase in processing.AddressRebases)
        {
            IcAddressedRange stored = IcRuleRanges.Resolve(selection.Layout, rebase.StoredAt);
            if (stored.Space != CompositionAddressSpaceIds.OutputImage || !b.Range.Contains(stored.Range) ||
                stored.Range.Length != sizeof(uint) || rebase.ImageBase != b.Range.Start || rebase.LocalBase != 0 ||
                !fields.Add(stored.Range.Start))
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "B-bank address rebase");
            }

            ByteRange localRange = new(checked(stored.Range.Start - b.Range.Start), stored.Range.Length);
            if (localRange.EndExclusive > localCapacity)
            {
                throw BankError(selection, IcFileErrorCode.RegionOutsideParent, "bank-local prefix address field");
            }

            rebases.Add((rebase, localRange));
        }

        return rebases.ToImmutable();
    }

    private static void ValidateBankReplaceReference(IcRuleSelection selection, IcRuleSelection local,
        FirmwareArtifactPayload reference, int count, Dictionary<string, IcRegion> views, out bool hasTrustedShape)
    {
        hasTrustedShape = false;
        long capacity = local.Layout.Size.Length!.Value;
        long delta = views["b-bank"].Range.Start;
        ImmutableArray<(IcAddressRebase Declaration, ByteRange LocalRange)> rebases = BankRebases(selection, capacity, views["b-bank"]);
        if (rebases.All(static item => item.Declaration.Restore))
        {
            (IcLocatedField header, ByteRange headerRange) = BankReplaceHeader(selection, views["a-bank"]);
            (IcLocatedField bHeader, ByteRange bHeaderRange) = BankReplaceHeader(selection, views["b-bank"]);
            if (bHeaderRange != new ByteRange(checked(delta + headerRange.Start), headerRange.Length))
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "bank Header relative locator");
            }

            long headerStart = headerRange.Start;
            _ = ValidateRuleBankAddress(selection, reference, header, bHeader, headerStart, "ilm-start-address-in-bin", "ilm-size",
                TpFlashHeaderFieldSubject.Ilm, capacity, delta, rebases);
            _ = ValidateRuleBankAddress(selection, reference, header, bHeader, headerStart, "dlm-start-address-in-bin", "dlm-size",
                TpFlashHeaderFieldSubject.Dlm, capacity, delta, rebases);
            ByteRange diff = ValidateRuleBankAddress(selection, reference, header, bHeader, headerStart,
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
                throw BankError(selection, IcFileErrorCode.MissingFact, "bank-local native input regions");
            }

            V2BankReferenceAdmission.ValidateBankNativeInputs(tp.Range.Start, regions, reference, diff, capacity, delta, count);
            hasTrustedShape = true;
            return;
        }

        ByteRange[] restores = [.. rebases.Where(static item => item.Declaration.Restore).Select(static item => item.LocalRange)];
        ByteRange[] fields = [.. rebases.Where(static item => !item.Declaration.Restore).Select(static item => item.LocalRange)];
        if (restores is not [ByteRange diffField] || fields.Length != 2 ||
            !local.Layout.Regions.TryGetValue("flash-image", out IcRegion? flash) ||
            !local.Layout.Regions.TryGetValue("fw-config-source", out IcRegion? source) ||
            !local.Layout.Regions.TryGetValue("fw-config-backup", out IcRegion? backup) ||
            source.Space != flash.Space || backup.Space != flash.Space ||
            !V2BankReferenceAdmission.HasPartialBankFirmwareConfig(source.Range, backup.Range) ||
            !flash.Range.Contains(source.Range) || !flash.Range.Contains(backup.Range) ||
            flash.Range.Start != 0 || flash.Range.EndExclusive > capacity)
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "partial bank-local native contract");
        }

        V2BankReferenceAdmission.ValidatePartialBankReference(reference, delta, fields, diffField, flash.Range);
        hasTrustedShape = true;
        // Only the declared exact-marker envelope is admitted; scalar decoding remains Domain-owned.
        ValidatePartialBankCount(selection, local, reference, views, count);
    }

    private static void ValidatePartialBankCount(IcRuleSelection selection, IcRuleSelection local,
        FirmwareArtifactPayload reference, Dictionary<string, IcRegion> views, int expected)
    {
        foreach ((string bank, int count) in ReadPartialBankCounts(selection, local, reference, views, expected))
        {
            if (count != expected)
            {
                throw BankError(selection, IcFileErrorCode.InvalidCompilation, PartialBankCountMismatchPrefix + bank);
            }
        }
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
            throw BankError(selection, IcFileErrorCode.MissingFact, "unique declared partial native-count envelope");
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
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "partial native count requires an exact marker envelope and u8le field");
        }

        IcAddressedRange countLocation = IcRuleRanges.Resolve(local.Layout, location.Endpoint);
        ByteRange countRange = countLocation.Range;
        if (countLocation.Space != envelope.Id || countRange.Length != 1 || countRange.EndExclusive > result.Length)
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "partial native-count field");
        }

        FirmwareMetadataField decoder = new(field.Id, countRange.Start, 1,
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
                throw BankError(selection, IcFileErrorCode.UnsupportedPlan, FirmwareNvtEndFlag.FallbackWriteRefusalCode);
            }
            int countStart = checked((int)((found ?? search.Range.Start) + marker.Offset + countRange.Start));
            if (found is null ||
                !decoder.TryDecode(bankBytes.Slice(countStart, 1), out FirmwareMetadataValue? value) ||
                value.UnsignedIntegerValue is not { } nativeCount)
            {
                throw BankError(selection, IcFileErrorCode.InvalidCompilation, PartialBankCountMismatchPrefix + bank.Id);
            }
            counts.Add(bank.Id, V2BankReferenceAdmission.RequirePartialBankNativeCount(nativeCount));
        }
        return counts;
    }

    // Diagnostic only: this cannot admit a reference rejected by the bank inspector.
    internal static CompositionIssue? InspectBankCountMismatch(IcRuleCatalog catalog,
        IcRuleSelection selection, FirmwareArtifactPayload reference)
    {
        if (!selection.Facts.TryGetValue("ic-count", out IcFactValue? declaredCount))
        {
            return null;
        }
        try
        {
            if (!selection.Layout.BankProcessing.Any(static bank => bank.AddressRebases.Any(static rebase => !rebase.Restore)))
            {
                Dictionary<string, IcRegion> views = BankReplaceViews(selection, reference);
                string? tpCodeRegion = selection.Layout.Banks.FirstOrDefault(static bank => bank.Id == "a-bank")?.TpCodeRegion;
                if (tpCodeRegion is null || !selection.Layout.Regions.TryGetValue(tpCodeRegion, out IcRegion? tp))
                {
                    return null;
                }
                (byte countA, byte countB) = V2BankReferenceAdmission.ReadAbNativeCounts(reference, tp.Range.Start, views["b-bank"].Range.Start);
                return V2BankReferenceAdmission.AbNativeCountMismatch(countA, countB);
            }
            int expected = checked((int)IcRuleSelector.ParseInteger(declaredCount));
            IcRuleSelection local = SelectBankLocal(catalog, selection, "a-bank", IcNumberSelectionTokens.NumberSelectorTopology(expected));
            Dictionary<string, int> counts = ReadPartialBankCounts(selection, local, reference,
                BankReplaceViews(selection, reference), expected);
            int a = counts["a-bank"];
            int b = counts["b-bank"];
            string? mismatch = a is >= 1 and <= 2 && b is >= 1 and <= 2
                ? V2CompositionPlanCompiler.PartialAbNativeCountMismatch(a, b) : null;
            return mismatch is null ? null : new CompositionIssue("input.bank-reference.invalid", mismatch, "replace-base");
        }
        catch (Exception exception) when (exception is IcBindingException or ArgumentException or OverflowException)
        {
            // Keep the inspector's original refusal when the declared counts cannot be decoded.
            return null;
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
            : throw BankError(selection, IcFileErrorCode.MissingFact, "unique declared reference TP Flash Header: " + bank.Id);
    }

    private static ByteRange BankReplaceHeaderField(IcRuleSelection selection, IcLocatedField header, string id)
    {
        IcMetadataField[] fields = [.. header.Resolved.Fields.Where(field => field.Id == id)];
        if (fields is not [IcMetadataField { Kind: "scalar", At: IcLocator.Range locator } field])
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, header.Id + "/" + id);
        }

        IcAddressedRange location = IcRuleRanges.Resolve(selection.Layout, locator.Endpoint);
        return location.Space == header.Id && OptionalText(field.Declaration, "decoder") ==
            (location.Range.Length == sizeof(uint) ? "u32le" : "u16le")
            ? location.Range
            : throw BankError(selection, IcFileErrorCode.InvalidField, "bank Header field address space/decoder: " + header.Id + "/" + id);
    }

    private static ByteRange ValidateRuleBankAddress(IcRuleSelection selection, FirmwareArtifactPayload reference,
        IcLocatedField header, IcLocatedField bHeader, long start, string addressId, string sizeId, TpFlashHeaderFieldSubject subject,
        long capacity, long delta, ImmutableArray<(IcAddressRebase Declaration, ByteRange LocalRange)> rebases)
    {
        ByteRange addressRange = BankReplaceHeaderField(selection, header, addressId);
        ByteRange sizeRange = BankReplaceHeaderField(selection, header, sizeId);
        if (BankReplaceHeaderField(selection, bHeader, addressId) != addressRange ||
            BankReplaceHeaderField(selection, bHeader, sizeId) != sizeRange)
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "bank Header field layouts differ: " + addressId + "/" + sizeId);
        }

        IcLocator.Range locator = (IcLocator.Range)header.Resolved.At!;
        long headerLength = IcRuleRanges.Resolve(selection.Layout, locator.Endpoint).Range.Length;
        if (addressRange.EndExclusive > headerLength || sizeRange.EndExclusive > headerLength)
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "bank Header field outside declared structure");
        }

        addressRange = new ByteRange(checked(start + addressRange.Start), addressRange.Length);
        sizeRange = new ByteRange(checked(start + sizeRange.Start), sizeRange.Length);
        if (addressRange.Length != sizeof(uint) || sizeRange.EndExclusive > capacity || sizeRange.Length is not (2 or 4) ||
            !rebases.Any(item => item.LocalRange == addressRange))
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, addressId);
        }

        V2BankReferenceAdmission.ValidateBankAddress(reference, addressId, subject, addressRange, sizeRange, capacity, delta);
        return addressRange;
    }

    private static CompositionPlan AssembleRuleBankReplace(IcRuleSelection selection,
        IcBankReplaceCompileRequest request, List<BankReferencePlanBinding> banks, Dictionary<string, IcRegion> views,
        IcExternalInvocation? admittedFinalizer)
    {
        long capacity = banks[0].Reference.LengthBytes;
        long delta = views["b-bank"].Range.Start;
        ImmutableArray<(IcAddressRebase Declaration, ByteRange LocalRange)> rebases = BankRebases(selection, capacity, views["b-bank"]);
        CompositionOperation[] relocation = [.. rebases.Select((item, index) => CompositionOperation.TransformScalar(
            $"bank-address-{index}", index, "tp-b-work", item.LocalRange, "tp-b-work", item.LocalRange,
            BankDeltaTransform(selection, ScalarTransformWidth.FourBytes, ScalarTransformByteOrder.LittleEndian,
                ScalarTransformAddendSource.RegionInstanceDelta(InstanceId("a-bank"), InstanceId("b-bank")), delta),
            OverlapPolicy.ReplaceExisting, "Declared IC bank-local address rebase."))];
        if (rebases.All(static item => item.Declaration.Restore))
        {
            return V2BankReferenceStages.AssembleBankReferencePlan(request.Reference, banks, capacity, delta, relocation);
        }

        CompositionOperation[] diff = [.. relocation.Where(operation => rebases.Any(item => item.Declaration.Restore && item.LocalRange == operation.TargetRange))];
        if (diff is not [CompositionOperation only])
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "partial DIFF restore");
        }

        IcExternalInvocation declaration = admittedFinalizer
            ?? throw BankError(selection, IcFileErrorCode.MissingFact, "declared typed AB finalizer");
        string finalize = declaration.Id;
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);

        if (!banks.Any(static bank => bank.BankInstanceId == "b-bank"))
        {
            // The shared assembly never appends a finalizer for A-only. No command is synthesized.
            return V2BankReferenceStages.AssembleBankReferencePlan(request.Reference, banks, capacity, delta, [], partialSliceTrace: true);
        }

        if (!request.BaseRequest.Processors.TryGetValue(finalize, out IcResolvedProcessor? processor))
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "resolved typed AB finalizer");
        }

        AdmitResolvedProcessor(selection, declaration, processor);
        AdmitRuleBankFinalizer(selection, declaration);
        ExternalProcessorInvocation resolved = new(processor.ProcessorId, processor.ToolBindingId,
            declaration.MayRead.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint).Range),
            declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint).Range),
            allowedWriteRangeSections: processor.WriteSections,
            stagedArtifactBindings: declaration.Artifacts.Select(artifact => new ExternalProcessorStagedArtifactBinding(
                artifact.Id, artifact.From.Space, IcRuleRanges.Resolve(selection.Layout, artifact.From).Range)),
            outputAssertions: processor.Assertions, protocolPlan: processor.Protocol);
        CompositionOperation finalizer = CompositionOperation.RunExternalProcessor(finalize, 0, stage.Space, stage.Range,
            resolved, OverlapPolicy.ReplaceExisting, "Declared IC AB finalization.");
        V2BankReferenceAdmission.ValidatePartialBankFinalizer(finalizer, delta, selection.Layout.Size.Length!.Value);
        return V2BankReferenceStages.AssemblePartialBankReferencePlan(request.Reference, banks, capacity, delta, only,
            finalizer, [.. rebases.Where(static item => !item.Declaration.Restore).Select(static item => item.LocalRange)]);

        string InstanceId(string bankId)
        {
            return selection.Layout.Banks.First(bank => bank.Id == bankId).InstanceId;
        }
    }

    private static void AdmitRuleBankFinalizer(IcRuleSelection selection, IcExternalInvocation declaration)
    {
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        IcAddressedRange[] reads = [.. declaration.MayRead.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint))];
        IcAddressedRange[] writes = [.. declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint))];
        if (!declaration.Pre.IsEmpty || declaration.Placement is not null || stage.Space != "ab-combiner-work" ||
            stage.Range != new ByteRange(0, selection.Layout.Size.Length!.Value) || writes.Length != 3 ||
            selection.Plan.Post.Length != writes.Length || reads.Any(read => read.Space != stage.Space || !stage.Range.Contains(read.Range)) ||
            declaration.Artifacts.Length != selection.Layout.Banks.Length)
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "partial AB finalizer staging/write contract");
        }

        foreach (IcBank bank in selection.Layout.Banks)
        {
            IcToolArtifact[] artifacts = [.. declaration.Artifacts.Where(artifact => artifact.Id == bank.Id)];
            if (artifacts is not [IcToolArtifact artifact] ||
                IcRuleRanges.Resolve(selection.Layout, artifact.From) != new IcAddressedRange(
                    CompositionAddressSpaceIds.OutputImage, selection.Layout.Regions[bank.Id].Range))
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "partial AB finalizer bank artifact: " + bank.Id);
            }
        }

        for (int index = 0; index < writes.Length; index++)
        {
            IcStep step = selection.Plan.Post[index];
            if (step.Kind != IcStepKind.Copy || step.From is null || step.To is null ||
                step.Overlap != OverlapPolicy.ReplaceExisting || !IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))
            {
                throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "partial AB finalizer publication");
            }

            IcAddressedRange source = IcRuleRanges.Resolve(selection.Layout, step.From);
            IcAddressedRange target = IcRuleRanges.Resolve(selection.Layout, step.To);
            if (writes[index].Space != stage.Space || source != writes[index] ||
                target.Space != CompositionAddressSpaceIds.OutputImage || target.Range != source.Range)
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "partial AB finalizer write range");
            }
        }
    }
}
