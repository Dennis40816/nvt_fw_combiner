// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        internal AddressSpace[] OrderedSpaces()
        {
            if (selection.Layout.MutableSpaceOrder.IsEmpty)
            {
                return [.. Spaces.Values];
            }

            HashSet<string> remaining = Spaces.Values
                .Where(static space => space.Mutability == AddressSpaceMutability.Mutable)
                .Select(static space => space.AddressSpaceId).ToHashSet(StringComparer.Ordinal);
            if (!selection.Layout.MutableSpaceOrder.All(remaining.Remove) || remaining.Count != 0)
            {
                throw Error(IcFileErrorCode.InvalidField, "mutable-space-order");
            }

            return [.. Spaces.Values.Where(static space => space.Mutability == AddressSpaceMutability.Immutable),
                .. selection.Layout.MutableSpaceOrder.Select(id => Spaces[id])];
        }
    }
}
