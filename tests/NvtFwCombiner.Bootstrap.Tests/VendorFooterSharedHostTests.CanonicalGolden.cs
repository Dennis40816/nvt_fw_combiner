// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Binds the canonical footer evidence through the existing production RuleRun host.</summary>
public sealed partial class VendorFooterSharedHostTests
{
    internal static async Task VerifyCanonicalFooterCaseAsync(JsonElement goldenCase)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, byte[]> inputs = ReadFooterGoldenInputs(goldenCase);
        byte[] expected = ReadFooterExpected(goldenCase, 262160);
        FooterFixture fixture = CreateFooterFixture(workspace, 0x40000, "nt51929-standard-merge-256k", false,
            icId: "NT51929", goldenInputs: inputs, declaredNaming: true);
        ManualTimeProvider clock = new(TimeZoneInfo.CreateCustomTimeZone(
            "canonical-footer-offset", TimeSpan.FromHours(8), "Canonical footer offset", "Canonical footer offset"));
        DateTimeOffset localInstant = new(2026, 10, 1, 19, 40, 15, TimeSpan.FromHours(8));
        clock.Advance(localInstant.ToUniversalTime() - DateTimeOffset.UnixEpoch);
        fixture = fixture with
        {
            Clock = clock,
            Request = fixture.Request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") },
        };
        const string routeId = "route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k";
        Assert.Equal(routeId, fixture.Runtime.Compilation.RouteId);
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        RuleRunContext context = new(fixture.Request, new AuthoringRevision(1), clock.GetLocalNow());
        CompiledRunRule compiled = await CompileFooterAsync(stages, context);

        ExecutedRunRule executed = Assert.IsType<ExecutedRunRule>(
            (await stages.ExecuteAsync(context, compiled, TestContext.Current.CancellationToken)).Value);

        Assert.Equal(localInstant, context.StartedAtLocal);
        Assert.Equal(CompositionExecutionStatus.Succeeded, executed.Execution.Status);
        CompositionOperation footer = compiled.Plan.OrderedOperations[^1];
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, footer.Kind);
        Assert.Equal("output-image", footer.SourceSpaceId);
        Assert.Equal("output-image", footer.TargetSpaceId);
        Assert.Equal(new ByteRange(0, 0x40000), footer.SourceRange);
        Assert.Equal(new ByteRange(0x40000, 16), Assert.Single(footer.DeclaredWriteRanges));
        Assert.Equal(new ByteRange(0x40000, 16), executed.Execution.Mutations[^1].TargetRange);
        AssertCompleteFooterBytes(expected, executed.Execution.OutputBytes.Span);
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"{goldenCase.GetProperty("caseId").GetString()} | {routeId} | complete 262160 bytes including footer | PASS");
    }

    /// <summary>The complete canonical comparison rejects a one-byte change in the footer tail.</summary>
    [Fact]
    public void CanonicalFooterComparisonRejectsChangedFinalByte()
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            ExperienceIds.StandardMerge, "nt51929-standard-merge-footer-20261001");
        byte[] expected = ReadFooterExpected(goldenCase, 262160);
        byte[] actual = [.. expected];
        actual[^1] ^= 1;

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertCompleteFooterBytes(expected, actual));
    }
}
