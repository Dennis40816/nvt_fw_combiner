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

    /// <summary>Only the admitted input projection validates a runtime request, including direct compiler input.</summary>
    [Fact]
    public void RuntimeReferenceAdmissionHasOneValidationCallSite()
    {
        string production = ReadProductionSources();
        string projection = ReadText("src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.RuntimeAdmission.cs");
        string compiler = ReadText("src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.cs");
        string standard = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Compilation.cs");
        string banks = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.CtrlRam.Ab.cs");

        Assert.Equal(1, CountOccurrences(production, "IcContractProjector.ValidateRuntimeReferenceRequest("));
        Assert.Contains("IcContractProjector.ValidateRuntimeReferenceRequest(", projection, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(standard, "IcRuntimeReferenceInputs.Admit("));
        Assert.Equal(1, CountOccurrences(banks, "IcRuntimeReferenceInputs.Admit("));
        Assert.Equal(3, CountOccurrences(production, "IcRuntimeReferenceInputs.Admit("));
        Assert.Contains("PreparedReference = inputs", standard, StringComparison.Ordinal);
        Assert.Contains("PreparedReference = bank.PreparedReference",
            ReadText("src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.BankReplace.cs"), StringComparison.Ordinal);
        AssertContainsAll(banks, "PreparedReference = inputs", "PreparedLocal = IcDocument.Value(compiled)");
        AssertContainsAll(compiler, "request.PreparedReference?.Matches(selection, request) != true", "IcRuntimeReferenceInputs.Admit(");
        Assert.Equal(2, CountOccurrences(compiler, "CheckOverlaps(issues);"));
    }

    /// <summary>The same retirement guard rejects a symbol that still exists in production.</summary>
    [Fact]
    public void RuntimeMappingRetirementGuardRejectsPresentSymbol()
    {
        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertNoProductionText("IcRuleCompiler"));
    }
}
