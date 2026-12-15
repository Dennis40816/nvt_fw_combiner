// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks typed property refusals without hiding contract differences or unexpected failures.</summary>
public sealed class IcContractStructuralComparerTests
{

    private sealed class PropertyValue(Exception? refusal)
    {
        public int Value => refusal is null ? 1 : throw refusal;
    }
}
