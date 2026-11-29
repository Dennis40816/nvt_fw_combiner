// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.Composition;

internal static class RuleInputGeometry
{
    // Structure C is another declaration producer for this input-geometry
    // owner. Domain retains normalization, length checks and runtime warnings.
    internal static AddressSpace CreateRuleInputAddressSpace(
        IcInput declaration, string bindingId, long actualLength, SourceMark mark,
        bool isCloneSource = false, SourceEnvelopeExtent? envelope = null, bool isExactCapacity = false)
    {
        if (envelope is not null)
        {
            return envelope.SourceSlotId != declaration.Id || envelope.ActualOutputLength != actualLength
                ? throw InvalidInput()
                : isCloneSource
                ? new AddressSpace(bindingId, envelope.ActualOutputLength, AddressSpaceMutability.Immutable)
                : new AddressSpace(bindingId, envelope.ActualOutputLength, AddressSpaceMutability.Immutable,
                    allowedInputLengths: [envelope.ActualOutputLength],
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
            (declaration.MinimumLength is { } minimum && actualLength < minimum && declaration.Padding is null) ||
            (declaration.MaximumLength is { } maximum && actualLength > maximum && oversize == InputOversizePolicy.Reject))
        {
            throw InvalidInput();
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
