// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.Composition;

internal static class BankReferenceAdmission
{
    internal const long PartialTpStart = 0xA000;
    internal const long PartialIlmAddress = 0xA100;
    internal const long PartialDlmAddress = 0xA110;
    internal const long PartialHeaderCrc = 0xA130;
    internal const long PartialFirmwareConfigStart = 0x22200;
    internal const long PartialFirmwareConfigLength = 0x780;

    internal static void ValidateSelectedBankCount(int count)
    {
        RequireBankShape(count is >= 1 and <= 2, "One or two selected banks are required.");
    }

    internal static void ValidateSelectedBank(string bankInstanceId, HashSet<string> seen)
    {
        RequireBankShape(bankInstanceId is "a-bank" or "b-bank" && seen.Add(bankInstanceId),
            "Selected banks must be unique canonical A/B instances.");
    }

    internal static int RequirePartialBankNativeCount(ulong? count)
    {
        return count is >= 1 and <= 2 ? checked((int)count.Value) :
            throw new ArgumentException(
                $"AB native IC count Read {(count is null ? "unavailable" : count.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))}; expected 1 or 2.");
    }

    internal static void ValidateRuntimeReferenceBankBinding(V2RuntimeReferenceReplaceCompileRequest request,
        string referenceId, long capacity, string message)
    {
        V2ExplicitMappingInputBinding[] references = [.. request.Bindings.Where(static binding =>
            binding.SlotId == CompositionAddressSpaceIds.ReferenceBase)];
        RequireBankShape(references.Length == 1 && references[0].BindingId == referenceId &&
            references[0].ExactLengthBytes == capacity, message);
    }

    /// <summary>Checks the shared source bindings of the selected Perfect or Partial banks.</summary>
    internal static V2ExplicitMappingInputBinding[] RequireSharedBankSources(
        V2RuntimeReferenceBankReplaceRequest request, V2ExplicitMappingInputBinding[]? sharedSources)
    {
        V2ExplicitMappingInputBinding[] sources = [.. request.Replace.Bindings
            .Where(static binding => binding.SlotId != CompositionAddressSpaceIds.ReferenceBase)
            .OrderBy(static binding => binding.BindingId, StringComparer.Ordinal)];
        RequireBankShape(sharedSources is null || sources.Select(static item => (item.BindingId, item.SlotId, item.ExactLengthBytes))
            .SequenceEqual(sharedSources.Select(static item => (item.BindingId, item.SlotId, item.ExactLengthBytes))),
            "Selected banks must share the same source bindings.");
        return sources;
    }

    // Closed native compatibility geometry, shared by both declaration compilers and catalog admission.
    internal static bool HasPartialBankFirmwareConfig(ByteRange source, ByteRange backup)
    {
        return source == new ByteRange(PartialFirmwareConfigStart, PartialFirmwareConfigLength) &&
            backup == new ByteRange(0x36000, PartialFirmwareConfigLength);
    }

    internal static void ValidateAbNativeCountViews(int bankCount, long referenceLength, long mapCapacity)
    {
        RequireBankShape(bankCount == 2 && referenceLength == mapCapacity,
            "AB native count requires two complete canonical bank views.");
    }

    internal static ByteRange[] PartialFinalizerWriteRanges(long delta)
    {
        return [new ByteRange(checked(delta + PartialIlmAddress), sizeof(uint)),
            new ByteRange(checked(delta + PartialDlmAddress), sizeof(uint)),
            new ByteRange(checked(delta + PartialHeaderCrc), sizeof(uint))];
    }

    internal static void ValidatePartialBankFinalizer(CompositionOperation finalizer, long delta, long imageCapacity)
    {
        ExternalProcessorInvocation invocation = finalizer.ExternalProcessorInvocation!;
        ValidatePartialBankFinalizer(invocation.ToolBindingId, invocation.ProcessorId, finalizer.TargetRange,
            invocation.AllowedWriteRanges, invocation.StagedArtifactBindings.Select(static binding =>
                (binding.ArtifactId, binding.SourceRange)), delta, imageCapacity);
    }

    internal static void ValidatePartialBankFinalizer(string toolBindingId, string processorId, ByteRange targetRange,
        IEnumerable<ByteRange> writes, IEnumerable<(string ArtifactId, ByteRange SourceRange)> artifacts,
        long delta, long imageCapacity)
    {
        RequireBankShape(toolBindingId == "legacy-combiner-1.14.0" &&
            processorId == (delta == 0x40000 ? "nfc-nt51950-ab-merge-combiner-v1" :
                "nfc-nt51951-ab-merge-combiner-v1") &&
            targetRange == new ByteRange(0, imageCapacity) &&
            writes.SequenceEqual(PartialFinalizerWriteRanges(delta)) &&
            artifacts.SequenceEqual(
            [
                ("a-bank", new ByteRange(0, delta)),
                ("b-bank", new ByteRange(delta, delta)),
            ]), "Partial AB finalizer lost its exact three-word B Header authority.");
    }

    internal static FirmwareArtifactPayload CaptureBankReference(
        FirmwareArtifactPayload reference, ByteRange bankRange, long localCapacity, string bindingId)
    {
        return bankRange.EndExclusive > reference.LengthBytes || localCapacity <= 0 || localCapacity > bankRange.Length
            ? throw new ArgumentOutOfRangeException(nameof(bankRange), "Bank or local prefix exceeds the captured Reference.")
            : new FirmwareArtifactPayload(bindingId,
                reference.Bytes.Slice(checked((int)bankRange.Start), checked((int)localCapacity)));
    }

    internal static void ValidateLocalBankPlan(CompositionPlan plan, long capacity,
        string message = "Bank-local compilation must retain the existing single Replace/postbuild contract.")
    {
        RequireBankShape(plan.OutputInitialization.Kind == ImageInitializationKind.Reference &&
            plan.OutputInitialization.Capacity == capacity &&
            plan.Initializations.Where(initial => initial.TargetSpaceId != plan.OutputSpaceId)
                .All(static initial => initial.Kind == ImageInitializationKind.Blank) &&
            plan.OrderedOperations.Count(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor) == 1,
            message);
    }

    internal static void ValidateBankAddress(FirmwareArtifactPayload reference, string fieldId,
        TpFlashHeaderFieldSubject subject, ByteRange addressField, ByteRange sizeField, long capacity, long delta)
    {
        ulong expected = ReadBankAddress(reference.Bytes, addressField.Start);
        ulong actual = ReadBankAddress(reference.Bytes, checked(delta + addressField.Start));
        string recovered = actual >= (ulong)delta ? $"0x{actual - (ulong)delta:X}" : "underflow";
        RequireBankShape(expected < (ulong)capacity && actual >= (ulong)delta && actual - (ulong)delta == expected,
            $"AB address mismatch: {fieldId}, B=0x{actual:X}, bank offset=0x{delta:X}, recovered={recovered}, expected A=0x{expected:X}.");
        long[] bankBases = [0L, delta];
        foreach (long bankBase in bankBases)
        {
            ReadOnlySpan<byte> fieldBytes = reference.Bytes.Slice(checked((int)(bankBase + sizeField.Start)), checked((int)sizeField.Length));
            ulong sizeCode = sizeField.Length switch
            {
                2 => BinaryPrimitives.ReadUInt16LittleEndian(fieldBytes),
                4 => BinaryPrimitives.ReadUInt32LittleEndian(fieldBytes),
                _ => throw new ArgumentException("Unsupported TP section-size width."),
            };
            // DIFF has its own count-dependent envelope, checked before calling the native processor below.
            RequireBankShape(subject == TpFlashHeaderFieldSubject.DlmDifference || expected + sizeCode + 1 <= (ulong)capacity,
                $"AB section out of bounds: {subject}, bank=0x{bankBase:X}, start=0x{expected:X}, size code=0x{sizeCode:X}.");
            if (subject == TpFlashHeaderFieldSubject.Dlm)
            {
                ValidateDlmOverlayDescriptor(checked((long)expected), capacity, bankBase);
            }
        }
    }

    internal static void ValidateBankNativeInputs(long tpStart, IReadOnlyDictionary<string, ByteRange> localRegions,
        FirmwareArtifactPayload reference, ByteRange diffAddressField, long capacity, long delta, int topologyCount)
    {
        RequireBankShape(localRegions.TryGetValue("fw-config-source", out ByteRange source),
            "Canonical FWConfig source envelope or selected topology is invalid.");
        ByteRange? fixedBackup = localRegions.TryGetValue("fw-config-backup", out ByteRange backup) ? backup : null;
        // Closed 1.13 compatibility preconditions, not a generic metadata resolver.
        // Recovered Combiner.c:1395-1423,1495,1515-1526 read the count/pointer and copy a full 4KiB page.
        // The two reader offsets below are relative to the trusted canonical TP region.
        // A new family/profile/tool contract requires a separately admitted implementation.
        const long pageLength = 0x1000;
        RequireBankShape(topologyCount is >= 1 and <= 8 && checked(source.Start + pageLength) <= capacity,
            "Canonical FWConfig source envelope or selected topology is invalid.");
        ByteRange? crcEnvelope = localRegions.TryGetValue("header-dlm-crc-7128-7144", out ByteRange crc) ? crc : null;
        RequireBankShape(topologyCount == 1 ||
            (crcEnvelope is not null && crcEnvelope.Value.Start == 0x7128 &&
             crcEnvelope.Value.Length >= checked((topologyCount - 1) * sizeof(uint))),
            "Canonical Cascade DIFF CRC envelope is invalid.");
        ByteRange? dynamicDiff = localRegions.TryGetValue("diff-ctrlram", out ByteRange diff) ? diff : null;
        ByteRange? dynamicTail = localRegions.TryGetValue("dynamic-diffdlm-layout-authority-tail", out ByteRange tail) ? tail : null;
        long[] bankBases = [0L, delta];
        foreach (long bankBase in bankBases)
        {
            byte count = reference.Bytes[checked((int)(bankBase + tpStart + 0x2B))];
            RequireBankShape(count == topologyCount,
                $"AB native IC count mismatch: bank=0x{bankBase:X}, read={count}, expected={topologyCount}.");
            uint pointer = ReadBankAddress(reference.Bytes, checked(bankBase + tpStart + 0x38));
            RequireBankShape(pointer == source.Start && checked(pointer + pageLength) <= capacity,
                $"AB FWConfig source mismatch: bank=0x{bankBase:X}, read=0x{pointer:X}, expected=0x{source.Start:X}, length=0x{pageLength:X}.");
            long diffStart = checked(ReadBankAddress(reference.Bytes, bankBase + diffAddressField.Start) - bankBase);
            ushort diffSizeCode = BinaryPrimitives.ReadUInt16LittleEndian(reference.Bytes.Slice(
                checked((int)(bankBase + 0x7120)), sizeof(ushort)));
            long diffStride = checked((long)diffSizeCode + 1);
            long diffEnd = diffStart + (diffStride * (count - 1));
            RequireBankShape(diffStart >= 0 && diffEnd <= capacity &&
                (count == 1 || (diffStride == 0x1400 && dynamicDiff is not null &&
                    diffStart == dynamicDiff.Value.Start && diffEnd <= dynamicDiff.Value.EndExclusive)),
                $"AB DIFF envelope mismatch: bank=0x{bankBase:X}, start=0x{diffStart:X}, stride=0x{diffStride:X}, count={count}.");
            long destination = checked(((diffEnd / pageLength) + 1) * pageLength);
            long destinationEnd = checked(destination + pageLength);
            bool allowed = count == 1
                ? fixedBackup is not null && fixedBackup.Value.Start == destination && fixedBackup.Value.Length == pageLength
                : dynamicDiff is not null && dynamicTail is not null &&
                  destination >= dynamicDiff.Value.Start && destinationEnd <= dynamicTail.Value.EndExclusive &&
                  dynamicDiff.Value.EndExclusive == dynamicTail.Value.Start;
            RequireBankShape(allowed && destinationEnd <= capacity,
                $"AB Backup destination mismatch: bank=0x{bankBase:X}, derived=0x{destination:X}, length=0x{pageLength:X}.");
        }
    }

    internal static void ValidatePartialBankReference(FirmwareArtifactPayload reference, long delta,
        IReadOnlyList<ByteRange> headerAddressFields, ByteRange diffAddressField, ByteRange processorView)
    {
        RequireBankShape(headerAddressFields.SequenceEqual([new ByteRange(PartialIlmAddress, sizeof(uint)), new ByteRange(PartialDlmAddress, sizeof(uint))]) &&
            diffAddressField == new ByteRange(0xA120, sizeof(uint)), "Partial AB Header fields differ from the canonical native contract.");
        foreach (long field in headerAddressFields.Select(static range => range.Start).Append(diffAddressField.Start))
        {
            uint expected = ReadBankAddress(reference.Bytes, field);
            uint actual = ReadBankAddress(reference.Bytes, checked(delta + field));
            RequireBankShape(actual >= delta && actual - delta == expected,
                $"AB address mismatch: field=0x{field:X}, B=0x{actual:X}, recovered={(actual >= delta ? $"0x{actual - delta:X}" : "underflow")}, expected A=0x{expected:X}.");
        }
        long[] bankBases = [0L, delta];
        foreach (long bankBase in bankBases)
        {
            RequireBankShape(ReadBankAddress(reference.Bytes, checked(bankBase + 0xA038)) == PartialFirmwareConfigStart,
                $"AB FWConfig source mismatch: bank=0x{bankBase:X}; expected 0x{PartialFirmwareConfigStart:X}.");
            foreach (ByteRange field in headerAddressFields)
            {
                uint start = ReadBankAddress(reference.Bytes, checked(bankBase + field.Start));
                uint sizeCode = ReadBankAddress(reference.Bytes, checked(bankBase + field.Start + 8));
                long localStart = checked(start - bankBase);
                RequireBankShape(localStart >= processorView.Start && checked(localStart + sizeCode + 1L) <=
                    processorView.EndExclusive,
                    $"AB section exceeds the native processor staging view: bank=0x{bankBase:X}, field=0x{field.Start:X}.");
                if (field == headerAddressFields[1])
                {
                    ValidateDlmOverlayDescriptor(localStart, processorView.EndExclusive, bankBase);
                }
            }
        }
    }

    private static void ValidateDlmOverlayDescriptor(long localStart, long processorViewEnd, long bankBase)
    {
        RequireBankShape(checked(localStart + 16) <= processorViewEnd,
            $"AB DLM overlay descriptor exceeds the native processor staging view: bank=0x{bankBase:X}.");
    }

    internal static uint ReadBankAddress(ReadOnlySpan<byte> bytes, long offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(checked((int)offset), sizeof(uint)));
    }

    internal static void RequireBankShape(bool condition, string message)
    {
        if (!condition)
        {
            throw new ArgumentException(message);
        }
    }

    internal static CompositionIssue? AbNativeCountMismatch(int countA, int countB)
    {
        return countA is >= 1 and <= 8 && countA == countB ? null
            : new CompositionIssue(CompositionIssueCodes.BankReferenceInvalid,
                $"AB native IC count mismatch: A Read {countA}, B Read {countB}; expected equal counts in 1..8.",
                "replace-base");
    }

    internal static string? PartialAbNativeCountMismatch(int countA, int countB)
    {
        return countA == countB ? null : $"AB native IC count mismatch: A Read {countA}, B Read {countB}.";
    }

    internal static (byte A, byte B) ReadAbNativeCounts(FirmwareArtifactPayload reference, long tpStart, long delta)
    {
        return (reference.Bytes[checked((int)(tpStart + 0x2B))],
            reference.Bytes[checked((int)(delta + tpStart + 0x2B))]);
    }

    internal static CompiledProfilePromotion CreateBankReferencePromotion()
    {
        return new CompiledProfilePromotion(CompiledProfilePromotionStage.ExecutableCandidate,
        [
            new CompiledProfilePromotionBlocker("ab-replace-golden", CompiledProfilePromotionBlockerKind.Golden,
                "Independent AB Replace output certification remains required.", []),
            new CompiledProfilePromotionBlocker("ab-replace-owner", CompiledProfilePromotionBlockerKind.HumanReview,
                "Firmware-owner certification of this exact AB Replace release candidate remains required.", []),
        ]);
    }

    private const string PartialBankSeedReason = "Clone only this bank's immutable local Reference slice.";
    private const string PartialBankPublishReason = "Publish only the selected local slice; retain the rest of each AB bank.";

    private static string BindBankSpace(string space, BankReferencePlanBinding bank)
    {
        return space == bank.LocalPlan.OutputSpaceId ? bank.WorkspaceId
            : bank.LocalPlan.AddressSpaces.Any(item => item.AddressSpaceId == space && item.Mutability == AddressSpaceMutability.Mutable)
                ? bank.WorkspaceId + "/local/" + space : space;
    }

    private static void AddBankScratch(BankReferencePlanBinding bank,
        Dictionary<string, AddressSpace> spaces, List<ImageInitialization> initializations)
    {
        foreach (ImageInitialization initial in bank.LocalPlan.Initializations.Where(initial => initial.TargetSpaceId != bank.LocalPlan.OutputSpaceId))
        {
            RequireBankShape(initial.Kind == ImageInitializationKind.Blank, "Bank-local scratch must have a declared blank initializer.");
            string target = BindBankSpace(initial.TargetSpaceId, bank);
            spaces.Add(target, new AddressSpace(target, initial.Capacity, AddressSpaceMutability.Mutable));
            initializations.Add(ImageInitialization.Blank(target, initial.Capacity, initial.FillByte));
        }
    }

    internal static CompositionPlan AssembleBankReferencePlan(
        FirmwareArtifactPayload reference, IReadOnlyList<BankReferencePlanBinding> banks,
        long capacity, long delta, IReadOnlyList<CompositionOperation> relocation, bool partialSliceTrace = false)
    {
        const string output = "ab-replace/output";
        Dictionary<string, AddressSpace> spaces = new(StringComparer.Ordinal)
        {
            [reference.ArtifactId] = new(reference.ArtifactId, reference.LengthBytes, AddressSpaceMutability.Immutable),
            [output] = new(output, reference.LengthBytes, AddressSpaceMutability.Mutable),
        };
        List<ImageInitialization> initializations = [ImageInitialization.Reference(output, reference.ArtifactId, reference.LengthBytes)];
        List<CompositionOperation> operations = [];
        foreach (BankReferencePlanBinding bank in banks)
        {
            spaces.Add(bank.Reference.ArtifactId, new AddressSpace(bank.Reference.ArtifactId, capacity, AddressSpaceMutability.Immutable));
            spaces.Add(bank.WorkspaceId, new AddressSpace(bank.WorkspaceId, capacity, AddressSpaceMutability.Mutable));
            initializations.Add(ImageInitialization.Blank(bank.WorkspaceId, capacity, 0));
            AddBankScratch(bank, spaces, initializations);
            foreach (AddressSpace space in bank.LocalPlan.AddressSpaces.Where(space =>
                         space.Mutability == AddressSpaceMutability.Immutable && space.AddressSpaceId != reference.ArtifactId))
            {
                RequireBankShape(!space.AddressSpaceId.StartsWith("ab-replace/", StringComparison.Ordinal), "Input binding collides with a private bank workspace.");
                _ = spaces.TryAdd(space.AddressSpaceId, space);
            }

            ByteRange wholeBank = new(0, capacity);
            operations.Add(CompositionOperation.CopyRange($"{bank.BankInstanceId}/seed", operations.Count,
                bank.Reference.ArtifactId, wholeBank, bank.WorkspaceId, wholeBank, OverlapPolicy.Reject,
                partialSliceTrace ? PartialBankSeedReason : "Clone only this bank's immutable Reference bytes."));
            if (bank.BankInstanceId == "b-bank")
            {
                foreach (CompositionOperation transform in relocation)
                {
                    operations.Add(BankRelocation(transform, bank, operations.Count,
                        ReadBankAddress(reference.Bytes, delta + transform.TargetRange.Start), restore: false));
                }
            }
        }

        foreach (BankReferencePlanBinding bank in banks)
        {
            foreach (CompositionOperation operation in bank.LocalPlan.OrderedOperations)
            {
                operations.Add(RebindBankOperation(operation, bank, operations.Count));
            }

            if (bank.BankInstanceId == "b-bank")
            {
                foreach (CompositionOperation transform in relocation)
                {
                    operations.Add(BankRelocation(transform, bank, operations.Count,
                        ReadBankAddress(reference.Bytes, transform.TargetRange.Start), restore: true));
                }
            }

            operations.Add(CompositionOperation.CopyRange($"{bank.BankInstanceId}/publish", operations.Count,
                bank.WorkspaceId, new ByteRange(0, capacity), output, bank.OutputRange, OverlapPolicy.Reject,
                partialSliceTrace ? PartialBankPublishReason : "Copy the selected processed bank into the immutable AB Reference clone."));
        }

        List<CompositionIssue> issues = [];
        CompositionOperationAdmission.ValidateOperationOverlaps(operations, issues);
        RequireBankShape(issues.Count == 0, string.Join("; ", issues.Select(static issue => issue.Message)));
        return new CompositionPlan(initializations, output, spaces.Values, operations);
    }

    internal static CompositionPlan AssemblePartialBankReferencePlan(
        FirmwareArtifactPayload reference, IReadOnlyList<BankReferencePlanBinding> banks,
        long capacity, long delta, CompositionOperation diff, CompositionOperation finalizer, IReadOnlyList<ByteRange> headerAddressFields)
    {
        const string output = "ab-replace/output";
        Dictionary<string, AddressSpace> spaces = new(StringComparer.Ordinal)
        {
            [reference.ArtifactId] = new(reference.ArtifactId, reference.LengthBytes, AddressSpaceMutability.Immutable),
            [output] = new(output, reference.LengthBytes, AddressSpaceMutability.Mutable),
        };
        List<ImageInitialization> initializations = [ImageInitialization.Reference(output, reference.ArtifactId, reference.LengthBytes)];
        List<CompositionOperation> operations = [];
        foreach (BankReferencePlanBinding bank in banks)
        {
            spaces.Add(bank.Reference.ArtifactId, new AddressSpace(bank.Reference.ArtifactId,
                capacity, AddressSpaceMutability.Immutable));
            spaces.Add(bank.WorkspaceId, new AddressSpace(bank.WorkspaceId,
                capacity, AddressSpaceMutability.Mutable));
            initializations.Add(ImageInitialization.Blank(bank.WorkspaceId, capacity, 0));
            AddBankScratch(bank, spaces, initializations);
            foreach (AddressSpace space in bank.LocalPlan.AddressSpaces.Where(space =>
                         space.Mutability == AddressSpaceMutability.Immutable && space.AddressSpaceId != reference.ArtifactId))
            {
                RequireBankShape(!space.AddressSpaceId.StartsWith("ab-replace/", StringComparison.Ordinal),
                    "Input binding collides with a private bank workspace.");
                _ = spaces.TryAdd(space.AddressSpaceId, space);
            }
            ByteRange localRange = new(0, capacity);
            operations.Add(CompositionOperation.CopyRange($"{bank.BankInstanceId}/seed", operations.Count,
                bank.Reference.ArtifactId, localRange, bank.WorkspaceId, localRange,
                OverlapPolicy.Reject, PartialBankSeedReason));
            if (bank.BankInstanceId == "b-bank")
            {
                foreach (ByteRange field in headerAddressFields)
                {
                    ScalarTransformAddendSource canonicalSource = diff.ScalarTransform!.AddendSource;
                    operations.Add(PartialHeaderRelocation(bank, operations.Count, field.Start, delta,
                        ReadBankAddress(reference.Bytes, checked(delta + field.Start)),
                        ScalarTransformAddendSource.RegionInstanceDelta(
                            canonicalSource.TargetRegionInstanceId!, canonicalSource.SourceRegionInstanceId!)));
                }
                operations.Add(BankRelocation(diff, bank, operations.Count,
                    ReadBankAddress(reference.Bytes, checked(delta + diff.TargetRange.Start)), restore: false));
            }
        }
        foreach (BankReferencePlanBinding bank in banks)
        {
            foreach (CompositionOperation operation in bank.LocalPlan.OrderedOperations)
            {
                operations.Add(RebindBankOperation(operation, bank, operations.Count));
            }
            if (bank.BankInstanceId == "b-bank")
            {
                operations.Add(BankRelocation(diff, bank, operations.Count,
                    ReadBankAddress(reference.Bytes, diff.TargetRange.Start), restore: true));
            }
            operations.Add(CompositionOperation.CopyRange($"{bank.BankInstanceId}/publish", operations.Count,
                bank.WorkspaceId, new ByteRange(0, capacity), output, bank.OutputRange,
                OverlapPolicy.Reject, PartialBankPublishReason));
        }
        if (banks.Any(static bank => bank.BankInstanceId == "b-bank"))
        {
            operations.Add(PartialAbFinalization(finalizer, output, operations.Count));
        }
        List<CompositionIssue> issues = [];
        CompositionOperationAdmission.ValidateOperationOverlaps(operations, issues);
        RequireBankShape(issues.Count == 0, string.Join("; ", issues.Select(static issue => issue.Message)));
        return new CompositionPlan(initializations, output, spaces.Values, operations);
    }

    private static CompositionOperation RebindBankOperation(
        CompositionOperation operation,
        BankReferencePlanBinding bank,
        int sequence)
    {
        string sourceReference = bank.LocalPlan.OutputInitialization.ReferenceSpaceId!;
        string Bind(string space)
        {
            return StringComparer.Ordinal.Equals(space, sourceReference) ? bank.Reference.ArtifactId
                : BindBankSpace(space, bank);
        }
        string id = $"{bank.BankInstanceId}/{operation.OperationId}";
        const OverlapPolicy overlap = OverlapPolicy.ReplaceExisting;
        return operation.Kind switch
        {
            CompositionOperationKind.ReplaceRange => CompositionOperation.ReplaceRange(
                id, sequence, Bind(operation.SourceSpaceId!), operation.SourceRange!.Value,
                Bind(operation.TargetSpaceId), operation.TargetRange,
                operation.TargetSpaceId == bank.LocalPlan.OutputSpaceId ? overlap : operation.OverlapPolicy,
                operation.Reason, operation.Provenance),
            CompositionOperationKind.PatchScalar => CompositionOperation.PatchScalar(
                id, sequence, Bind(operation.TargetSpaceId), operation.TargetRange, operation.PatchBytes.ToArray(),
                overlap, operation.Reason, operation.Provenance),
            CompositionOperationKind.RunExternalProcessor => CompositionOperation.RunExternalProcessor(
                id, sequence, Bind(operation.TargetSpaceId), operation.TargetRange,
                RebindProcessor(operation.ExternalProcessorInvocation!), overlap, operation.Reason, operation.Provenance),
            CompositionOperationKind.CopyRange => CompositionOperation.CopyRange(id, sequence,
                Bind(operation.SourceSpaceId!), operation.SourceRange!.Value, Bind(operation.TargetSpaceId), operation.TargetRange,
                operation.TargetSpaceId == bank.LocalPlan.OutputSpaceId ? overlap : operation.OverlapPolicy,
                operation.Reason, operation.Provenance),
            CompositionOperationKind.FillRange => CompositionOperation.FillRange(id, sequence,
                Bind(operation.TargetSpaceId), operation.TargetRange, operation.FillByte!.Value,
                operation.TargetSpaceId == bank.LocalPlan.OutputSpaceId ? overlap : operation.OverlapPolicy,
                operation.Reason, operation.Provenance),
            CompositionOperationKind.TransformScalar => CompositionOperation.TransformScalar(id, sequence,
                Bind(operation.SourceSpaceId!), operation.SourceRange!.Value, Bind(operation.TargetSpaceId), operation.TargetRange,
                operation.ScalarTransform!, operation.TargetSpaceId == bank.LocalPlan.OutputSpaceId ? overlap : operation.OverlapPolicy,
                operation.Reason, operation.Provenance),
            CompositionOperationKind.ExclusiveMerge or CompositionOperationKind.AppendVendorFooter => throw new ArgumentOutOfRangeException(nameof(operation)),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        ExternalProcessorInvocation RebindProcessor(ExternalProcessorInvocation processor)
        {
            return new ExternalProcessorInvocation(
                processor.ProcessorId, processor.ToolBindingId, processor.AllowedReadRanges, processor.AllowedWriteRanges,
                processor.StagedSourceBindings.Select(binding => new ExternalProcessorStagedSourceBinding(
                    Bind(binding.SourceSpaceId), binding.SourceRange, binding.FirmwareRange)),
                processor.AllowedWriteRangeSections,
                processor.StagedArtifactBindings.Select(binding => new ExternalProcessorStagedArtifactBinding(
                    binding.ArtifactId, Bind(binding.SourceSpaceId), binding.SourceRange)),
                processor.OutputAssertions, processor.ProtocolPlan);
        }
    }

    // Feature: NfcBankReferenceRebase
    private static CompositionOperation BankRelocation(
        CompositionOperation canonical,
        BankReferencePlanBinding bank,
        int sequence,
        ulong expected,
        bool restore)
    {
        ScalarTransform transform = canonical.ScalarTransform!;
        ScalarTransformAddendSource authority = transform.AddendSource;
        return CompositionOperation.TransformScalar(
            $"{bank.BankInstanceId}/{(restore ? "restore" : "normalize")}/{canonical.OperationId}", sequence,
            bank.WorkspaceId, canonical.SourceRange!.Value, bank.WorkspaceId, canonical.TargetRange,
            new ScalarTransform(transform.Width, transform.ByteOrder, restore ? transform.Addend : -transform.Addend,
                expected, transform.OverflowPolicy, restore ? authority : ScalarTransformAddendSource.RegionInstanceDelta(
                    authority.TargetRegionInstanceId!, authority.SourceRegionInstanceId!)),
            OverlapPolicy.ReplaceExisting, restore ? "Restore canonical B addresses after local postbuild."
                : "Normalize B addresses to the verified A Header addresses before postbuild.", canonical.Provenance);
    }

    private static CompositionOperation PartialHeaderRelocation(
        BankReferencePlanBinding bank, int sequence, long field, long delta, ulong expected,
        ScalarTransformAddendSource addendSource)
    {
        ByteRange range = new(field, sizeof(uint));
        return CompositionOperation.TransformScalar(
            $"{bank.BankInstanceId}/normalize/header-0x{field:X}", sequence,
            bank.WorkspaceId, range, bank.WorkspaceId, range,
            new ScalarTransform(ScalarTransformWidth.FourBytes, ScalarTransformByteOrder.LittleEndian,
                -delta, expected, ScalarTransformOverflowPolicy.Reject, addendSource),
            OverlapPolicy.ReplaceExisting,
            "Normalize the verified B Header address before the existing local CtrlRAM postbuild.");
    }

    private static CompositionOperation PartialAbFinalization(CompositionOperation canonical,
        string output, int sequence)
    {
        ExternalProcessorInvocation source = canonical.ExternalProcessorInvocation!;
        ExternalProcessorInvocation invocation = new(source.ProcessorId, source.ToolBindingId,
            source.AllowedReadRanges, source.AllowedWriteRanges,
            source.StagedSourceBindings.Select(binding => new ExternalProcessorStagedSourceBinding(
                output, binding.SourceRange, binding.FirmwareRange)), source.AllowedWriteRangeSections,
            source.StagedArtifactBindings.Select(binding => new ExternalProcessorStagedArtifactBinding(
                binding.ArtifactId, output, binding.SourceRange)), source.OutputAssertions, source.ProtocolPlan);
        return CompositionOperation.RunExternalProcessor("ab-replace/b-finalize", sequence, output,
            canonical.TargetRange, invocation, OverlapPolicy.ReplaceExisting,
            "Use the trusted AB stage once to relocate B ILM/DLM and recalculate its Header CRC.",
            canonical.Provenance);
    }
}

internal sealed record BankReferencePlanBinding(
    string BankInstanceId, string WorkspaceId, ByteRange OutputRange,
    FirmwareArtifactPayload Reference, CompositionPlan LocalPlan);
