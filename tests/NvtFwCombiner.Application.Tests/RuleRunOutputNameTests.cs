// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionOutputNameResolverTests
{
    /// <summary>The rule and composition renderers share the supplied local calendar date.</summary>
    [Fact]
    public void RuleNamingUsesLocalRunDateAcrossUtcMidnight()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        DateTimeOffset local = RunTime.ToOffset(TimeSpan.FromHours(8));

        OutputNameResolution actual = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            NormalFlashCodeOutput().FileNameTemplate, false, fixture.AcceptedInspection, [fixture.InputSummary], RunTime, runDateLocal: local);
        OutputNameResolution current = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            NormalFlashCodeOutput().FileNameTemplate, false, fixture.AcceptedInspection, [fixture.InputSummary], local);

        Assert.Equal("NT51929_FlashCode_D8205T8004_20260729.bin", actual.FileName);
        Assert.Equal(actual.FileName, current.FileName);
        Assert.Equal(RunTime, current.Summary?.ResolvedAtUtc);
        Assert.Equal("run-date-local", Assert.IsType<OutputNamingSummary>(actual.Summary).DateSource);
    }
}
