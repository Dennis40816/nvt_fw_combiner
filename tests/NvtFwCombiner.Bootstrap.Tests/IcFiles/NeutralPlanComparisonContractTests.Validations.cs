// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Negative controls for validations outside the byte operation plan.</summary>
public sealed partial class NeutralPlanComparisonContractTests
{
    /// <summary>Removing a nonuniform check cannot compare equal.</summary>
    [Fact]
    public void RemovedNonuniformCheckIsReported()
    {
        Assert.Contains(NeutralPlanComparison.CompareValidations([Uniform(CompiledValidationSeverity.Warning, new ByteRange(0, 8))], []),
            static difference => difference.Path == "validations.count" && difference.Expected == "1" && difference.Actual == "0");
    }

    /// <summary>Changing a half-open checked range cannot compare equal.</summary>
    [Fact]
    public void ChangedNonuniformRangeIsReported()
    {
        Assert.Contains(NeutralPlanComparison.CompareValidations(
            [Uniform(CompiledValidationSeverity.Warning, new ByteRange(0, 8))],
            [Uniform(CompiledValidationSeverity.Warning, new ByteRange(0, 7))]),
            static difference => difference.Path == "validations[0].ranges[0].endExclusive");
    }

    /// <summary>Changing only severity cannot compare equal.</summary>
    [Fact]
    public void ChangedValidationSeverityIsReported()
    {
        Assert.Contains(NeutralPlanComparison.CompareValidations(
            [Uniform(CompiledValidationSeverity.Warning, new ByteRange(0, 8))],
            [Uniform(CompiledValidationSeverity.Error, new ByteRange(0, 8))]),
            static difference => difference.Path == "validations[0].severity");
    }

    private static CompiledUniformInputRangeValidation Uniform(CompiledValidationSeverity severity, ByteRange range)
    {
        return CompiledValidationRequirements.RejectUniformInputRanges("synthetic-check", severity,
            "synthetic.nonuniform", "source", [range]);
    }
}
