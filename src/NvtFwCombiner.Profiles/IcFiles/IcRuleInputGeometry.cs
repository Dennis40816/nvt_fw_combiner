// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleInputGeometry
{
    internal static long LongestCapturedInputLength(IcRuleSelection selection, ImmutableArray<IcResolvedInput> inputs)
    {
        long[] lengths = [.. inputs.Where(input =>
            selection.Layout.Inputs.TryGetValue(input.SlotId, out IcInput? declaration) &&
            (declaration.Required || selection.Facts.ContainsKey(input.SlotId)))
            .Select(static input => input.Length)];
        return lengths.Length == 0
            ? throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark, "length.inputs"))
            : lengths.Max();
    }

    internal static long? WholeInputTemplateLength(IcRuleSelection selection, string source)
    {
        return selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .SelectMany(static step => step.OverlaySources).OfType<IcEndpoint.WholeInput>()
            .Any(endpoint => endpoint.Space == source) && selection.Layout.Inputs.TryGetValue(source, out IcInput? declaration)
            ? CreateDeclaredRuleInputAddressSpace(declaration, selection.Plan.Mark).Length : null;
    }

    internal static AddressSpace CreateDeclaredRuleInputAddressSpace(IcInput declaration, SourceMark mark)
    {
        // Only the shortest declared input can prove coverage for every admitted
        // input. The existing geometry owner applies admission and normalization.
        long length = declaration.Sizes.IsEmpty ? declaration.MinimumLength ?? 1 : declaration.Sizes.Min();
        return CreateRuleInputAddressSpace(declaration, declaration.Id, length, mark);
    }

    internal static AddressSpace CreateMetadataInputAddressSpace(IcInput declaration, SourceMark mark, long? templateCapacity)
    {
        // Unbounded merge inputs have optional metadata at template addresses.
        // This checks declaration geometry, not runtime source coverage; the
        // metadata reader still reports unavailable bytes on a shorter capture.
        return templateCapacity is { } capacity && declaration is
        { Sizes.IsEmpty: true, MinimumLength: null, MaximumLength: null, Padding: null, TooLong: "reject" }
            ? new AddressSpace(declaration.Id, capacity, AddressSpaceMutability.Immutable)
            : CreateDeclaredRuleInputAddressSpace(declaration, mark);
    }

    // IC declaration admission only. Domain retains normalization, length
    // checks and warnings; the V2 declaration path retires with its compiler.
    internal static AddressSpace CreateRuleInputAddressSpace(
        IcInput declaration, string bindingId, long actualLength, SourceMark mark,
        bool isCloneSource = false, SourceEnvelopeExtent? envelope = null, bool isExactCapacity = false,
        bool preserveWholeInput = false)
    {
        if (envelope is not null)
        {
            return envelope.SourceSlotId != declaration.Id || envelope.ActualSourceLength != actualLength
                ? throw InvalidInput()
                : isCloneSource
                ? new AddressSpace(bindingId, envelope.ActualSourceLength, AddressSpaceMutability.Immutable)
                : new AddressSpace(bindingId, envelope.ActualSourceLength, AddressSpaceMutability.Immutable,
                    allowedInputLengths: [envelope.ActualSourceLength],
                    expectedInputLengths: envelope.ExpectedOuterLengths,
                    unexpectedInputLengthIssueCode: envelope.UnexpectedLengthIssueCode);
        }

        InputOversizePolicy oversize = declaration.TooLong switch
        {
            "reject" => InputOversizePolicy.Reject,
            "truncate-warning" => InputOversizePolicy.TruncateWithWarning,
            "coverage-warning" => InputOversizePolicy.ExtractDeclaredRange,
            _ => throw InvalidInput(),
        };
        if (actualLength <= 0 ||
            (declaration.MaximumLength is { } maximum && actualLength > maximum && oversize == InputOversizePolicy.Reject))
        {
            throw InvalidInput();
        }
        if (declaration.MinimumLength is { } minimum && actualLength < minimum && declaration.Padding is null)
        {
            // Captured-input compilation must retain the source-view inspection refusal.
            throw oversize == InputOversizePolicy.ExtractDeclaredRange
                ? new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, bindingId)
                {
                    CompilationIssues = [new CompositionIssue(CompositionIssueCodes.InputSourceViewIncomplete,
                        $"Input '{bindingId}' does not cover the declared source view.", bindingId)],
                })
                : InvalidInput();
        }

        long length = actualLength;
        if (!declaration.Sizes.IsEmpty && !declaration.Sizes.Contains(actualLength))
        {
            long shortest = declaration.Sizes.Min();
            long longest = declaration.Sizes.Max();
            length = actualLength < shortest ? shortest : actualLength > longest ? longest : throw InvalidInput();
        }
        else if (declaration.Sizes.IsEmpty)
        {
            if (oversize == InputOversizePolicy.ExtractDeclaredRange && declaration.MinimumLength is { } coverage)
            {
                length = coverage;
            }
            else if (declaration.Padding is not null && declaration.MinimumLength is { } padded)
            {
                length = Math.Max(actualLength, padded);
            }
            else if (declaration.MaximumLength is { } limit)
            {
                length = Math.Min(actualLength, limit);
            }
        }

        return (actualLength < length && declaration.Padding is null) ||
            (actualLength > length && oversize == InputOversizePolicy.Reject)
            ? throw InvalidInput()
            : preserveWholeInput
            ? new AddressSpace(bindingId, actualLength, AddressSpaceMutability.Immutable,
                allowedInputLengths: [actualLength],
                expectedInputLengths: declaration.ContainerSizes.IsEmpty ? null : declaration.ContainerSizes)
            : new AddressSpace(bindingId, length, AddressSpaceMutability.Immutable,
                inputPaddingByte: declaration.Padding, inputOversizePolicy: oversize,
                allowedInputLengths: !isCloneSource && (isExactCapacity || !declaration.Sizes.IsEmpty) &&
                    declaration.Padding is null && oversize == InputOversizePolicy.Reject ? [length] : null,
                expectedInputLengths: declaration.ContainerSizes.IsEmpty ? null : declaration.ContainerSizes);

        IcBindingException InvalidInput()
        {
            return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, bindingId));
        }
    }
}
