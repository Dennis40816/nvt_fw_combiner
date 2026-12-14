// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using static NvtFwCombiner.Profiles.Composition.BankReferenceAdmission;

namespace NvtFwCombiner.Profiles.V2;

// Plan-only projection shared by trusted V2 and IC declarations. No catalog identity is invented.
internal sealed record BankReferencePlanBinding(
    string BankInstanceId, string WorkspaceId, ByteRange OutputRange,
    FirmwareArtifactPayload Reference, CompositionPlan LocalPlan);

internal static partial class V2BankReferenceStages
{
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
