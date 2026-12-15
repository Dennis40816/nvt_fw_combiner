// Copyright (c) 2026. All rights reserved.

using System.Runtime.CompilerServices;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks bank source identity allowances through the route matrix comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {

    }

    // Fault injection only: the Domain constructor computes this immutable value, so ordinary construction cannot corrupt it.
    // Each caller owns a freshly materialized composition; no cached product or published declaration is mutated.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<DefinitionContentHash>k__BackingField")]
    private static extern ref string BankDefinitionHashForTamper(IcReferenceBankCompilationContext bank);
}
