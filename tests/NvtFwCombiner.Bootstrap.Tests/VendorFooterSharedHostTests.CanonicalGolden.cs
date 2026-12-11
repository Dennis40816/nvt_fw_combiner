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
    internal const string CanonicalFooterCaseId = CanonicalGoldenTestData.Nt51929FooterCaseId;

    private static string CanonicalFooterCaseRoot => Path.Combine(CanonicalGoldenTestData.Root,
        "NT51929", "standard-merge", "vendor-footer-256k", "topology-unscoped", CanonicalFooterCaseId);

    internal static async Task VerifyCanonicalFooterCaseAsync(string caseId)
    {
        JsonElement goldenCase = LoadCanonicalFooterCase(caseId);
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, byte[]> inputs = ReadFooterGoldenInputs(goldenCase, CanonicalFooterCaseRoot);
        byte[] expected = ReadFooterExpected(goldenCase, 262160, CanonicalFooterCaseRoot);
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

    /// <summary>The complete comparison rejects a one-byte change in the footer tail of a 262160-byte image.</summary>
    [Fact]
    public void CanonicalFooterComparisonRejectsChangedFinalByte()
    {
        // Synthetic bytes keep this comparator check in every shard; the owner case needs the mirror.
        byte[] expected = new byte[262160];
        for (int index = 0; index < expected.Length; index++)
        {
            expected[index] = (byte)((index * 31) + 7);
        }

        byte[] actual = [.. expected];
        actual[^1] ^= 1;

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertCompleteFooterBytes(expected, actual));
    }

    private static JsonElement LoadCanonicalFooterCase(string caseId)
    {
        if (!RepositoryPaths.IsTestDataRootConfigured)
        {
            Assert.Skip("nvt-testdata mirror is not configured, the mirror job runs this case");
        }

        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            ExperienceIds.StandardMerge, caseId, CanonicalFooterCaseRoot);
        _ = CanonicalGoldenTestData.RequireDisposition(
            goldenCase, CanonicalGoldenTestDispositionKind.DirectFullOutput);
        return goldenCase;
    }
}
