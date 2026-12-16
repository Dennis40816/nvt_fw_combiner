// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Binds the canonical footer evidence through the existing production Composition host.</summary>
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
        DateTimeOffset localInstant = new(2026, 10, 1, 19, 40, 15, TimeSpan.FromHours(8));
        fixture = fixture with { Started = localInstant };
        const string routeId = "route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k";
        Assert.Equal(routeId, fixture.RouteId);
        CompositionRunRequest compiled = Bind(fixture);
        CompositionRunResult executed = await BuildAsync(fixture, workspace, compiled);

        Assert.Equal(localInstant, executed.Report.StartedAtUtc);
        Assert.Equal(CompositionExecutionStatus.Succeeded, executed.Status);
        CompositionOperation footer = compiled.CompiledComposition.Plan.OrderedOperations[^1];
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, footer.Kind);
        Assert.Equal("output-image", footer.SourceSpaceId);
        Assert.Equal("output-image", footer.TargetSpaceId);
        Assert.Equal(new ByteRange(0, 0x40000), footer.SourceRange);
        Assert.Equal(new ByteRange(0x40000, 16), Assert.Single(footer.DeclaredWriteRanges));
        Assert.Equal(new ByteRange(0x40000, 16), executed.Report.Mutations[^1].TargetRange);
        // Item 45 changed the blank fill from 00 to FF, and the footer's checksum32 covers the blank range.
        // Check the produced checksum against the produced image, then compare all owner bytes under the old fill.
        byte[] actual = executed.OutputBytes.ToArray();
        Assert.Equal(Checksum32(actual.AsSpan(0, 0x40000)), actual.AsSpan(0x40008, 4).ToArray());
        byte[] previous = StandardMergeTestSupport.PreviousBlankFill("NT51929", actual);
        Checksum32(previous.AsSpan(0, 0x40000)).CopyTo(previous.AsSpan(0x40008));
        AssertCompleteFooterBytes(expected, previous);
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"{goldenCase.GetProperty("caseId").GetString()} | {routeId} | complete 262160 bytes including footer | PASS");
    }

    private static byte[] Checksum32(ReadOnlySpan<byte> covered)
    {
        uint sum = 0;
        foreach (byte value in covered)
        {
            sum = unchecked(sum + value);
        }

        byte[] bytes = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, unchecked(0U - sum));
        return bytes;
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
