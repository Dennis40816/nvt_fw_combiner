// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents the retired second runtime mapping admission from returning.</summary>
public sealed partial class RetirementBoundaryTests
{
    /// <summary>The deleted declaration and its caller remain absent from production source.</summary>
    [Fact]
    public void RepeatedRuntimeMappingAdmissionStaysRetired()
    {
        AssertNoProductionText("AdmitRuntimeMappings");
    }

    /// <summary>The same retirement guard rejects a symbol that still exists in production.</summary>
    [Fact]
    public void RuntimeMappingRetirementGuardRejectsPresentSymbol()
    {
        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertNoProductionText("IcRuleCompiler"));
    }
}
