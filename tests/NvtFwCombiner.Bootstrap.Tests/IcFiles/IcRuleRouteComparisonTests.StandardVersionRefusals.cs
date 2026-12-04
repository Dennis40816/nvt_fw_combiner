// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the shared V2 refusal of version writes outside declared firmware-config authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Unowned and out-of-image version ranges retain the exact V2 invalid-edit reason.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(0x40000)]
        public void StandardVersionUndeclaredRangeKeepsV2Reason(long sourceStart)
        {
            (V2CompositionPlanCompileResult expected, IcFileResult<IcCompiledRulePlan> actual) = Comparison.CompareVersionOrder(200, VersionEdit(sourceStart));

            Assert.False(expected.IsCompiled);
            Assert.Equal("profile.v2.runtime-reference-replace.firmware-version-edit-invalid", Assert.Single(expected.Issues).Code);
            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error;
            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Equal(Assert.Single(expected.Issues).Code, error.Subject);
        }
    }
}
