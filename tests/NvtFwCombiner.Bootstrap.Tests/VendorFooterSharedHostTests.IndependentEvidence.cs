// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>Independent Python standard-library results over manifest-verified complete Golden outputs.</summary>
    public static TheoryData<string, int, string, string> IndependentFooterCases()
    {
        // inxe1-footer-reference.py reads each manifest expected-output, validates size/SHA-256,
        // and uses struct.pack('<I'), zlib.crc32 and hashlib. No production calculator is used.
        // Local instant: 2026-12-06T23:59:59+08:00. For 1024K only, append 512K of FF
        // to both the 51951-dp-512k DP input and expected output. This is synthetic evidence.
        // Item 45 updates only the NT51928 vectors from the independently derived FF golden.
        // Methods are in declared order: checksum32, crc32, md5, sha1, sha256.
        (string CaseId, int Capacity, string[] Hex)[] vectors =
        [
            ("51950-dp-256k", 0x40000,
                ["2026120623595900195558FE00000000", "20261206235959012A2DA3ED00000000",
                    "2026120623595902F283E51C00000000", "2026120623595903F30726FE00000000", "202612062359590411932F3500000000"]),
            ("51951-dp-512k", 0x80000,
                ["20261206235959009A555EFA00000000", "2026120623595901AC0A7AC100000000",
                    "20261206235959024AEFC50E00000000", "2026120623595903CB87BC9900000000", "20261206235959043266FAE200000000"]),
            ("51951-dp-512k", 0x100000,
                ["20261206235959009A5566F200000000", "2026120623595901B8B66BB900000000",
                    "20261206235959021D1F9D4F00000000", "2026120623595903725CD0B700000000", "2026120623595904B7B50CD300000000"]),
            ("nt51928-gen-flash", 0x80000,
                ["20261206235959009F8878FB00000000", "202612062359590163B4ED0E00000000",
                    "20261206235959028C5482F100000000", "2026120623595903F42E44FF00000000", "2026120623595904628F0BE500000000"]),
        ];
        string[] algorithms = ["checksum32", "crc32", "md5", "sha1", "sha256"];
        TheoryData<string, int, string, string> rows = [];
        foreach ((string caseId, int capacity, string[] hex) in vectors)
        {
            for (int method = 0; method < algorithms.Length; method++)
            {
                rows.Add(caseId, capacity, algorithms[method], hex[method]);
            }
        }
        return rows;
    }

    /// <summary>All five methods preserve the complete off output and append exactly the independently pinned footer.</summary>
    [Theory]
    [MemberData(nameof(IndependentFooterCases))]
    public async Task StandardMergeMatchesIndependentCompleteOutput(string caseId, int capacity, string algorithm, string expectedHex)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        ArgumentNullException.ThrowIfNull(algorithm);
        ArgumentNullException.ThrowIfNull(expectedHex);
        using TempWorkspace workspace = TempWorkspace.Create();
        (FooterFixture fixture, byte[] expectedPrefix) = GoldenFooterFixture(workspace, caseId, capacity);
        fixture = fixture with { Intent = new VendorFooterIntent("inx", "inx-footer", algorithm) };
        CompositionRunRequest compiled = Bind(fixture);
        CompositionRunResult executed = await BuildAsync(fixture, workspace, compiled);
        CompositionExecutionResult off = CompositionEngine.Execute(fixture.Host.CompiledComposition.Plan,
            new CompositionExecutionInput(fixture.Bytes));

        Assert.Equal(CompositionExecutionStatus.Succeeded, off.Status);
        AssertCompleteFooterBytes(expectedPrefix, off.OutputBytes.Span);
        Assert.Equal(CompositionExecutionStatus.Succeeded, executed.Status);
        AssertCompleteFooterBytes([.. expectedPrefix, .. Convert.FromHexString(expectedHex)], executed.OutputBytes.Span);
        Assert.Equal(off.OutputBytes.ToArray(), executed.OutputBytes[..capacity].ToArray());
        CompositionOperation footer = compiled.CompiledComposition.Plan.OrderedOperations[^1];
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, footer.Kind);
        Assert.Equal("output-image", footer.SourceSpaceId);
        Assert.Equal("output-image", footer.TargetSpaceId);
        Assert.Equal(new ByteRange(0, capacity), footer.SourceRange);
        Assert.Equal(new ByteRange(capacity, 16), Assert.Single(footer.DeclaredWriteRanges));
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, executed.Report.Mutations[^1].Kind);
        Assert.Equal(new ByteRange(capacity, 16), executed.Report.Mutations[^1].TargetRange);
    }

    /// <summary>Changing one selected LDC byte changes each complete footer to its independent Python value.</summary>
    [Theory]
    [InlineData("checksum32", "20261206235959009E8878FB00000000")]
    [InlineData("crc32", "20261206235959018C51E5F100000000")]
    [InlineData("md5", "2026120623595902EDB57FC800000000")]
    [InlineData("sha1", "20261206235959039174DAE100000000")]
    [InlineData("sha256", "202612062359590445B7F77200000000")]
    public async Task IndependentFooterCoversSelectedLdcByte(string algorithm, string expectedHex)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        ArgumentNullException.ThrowIfNull(expectedHex);
        using TempWorkspace workspace = TempWorkspace.Create();
        // Same reference-script inputs as nt51928-gen-flash, except output-image[0x40000] ^= 1.
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.StandardMerge, "nt51928-gen-flash");
        Dictionary<string, byte[]> inputs = ReadFooterGoldenInputs(goldenCase, CanonicalGoldenTestData.Root);
        inputs["ldc-input"][0x40000] ^= 1;
        byte[] expected = ReadFooterExpected(goldenCase, 0x80000, CanonicalGoldenTestData.Root);
        expected[0x40000] ^= 1;
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51928-standard-merge-512k", true,
            icId: "NT51928", goldenInputs: inputs);
        fixture = fixture with { Intent = new VendorFooterIntent("inx", "inx-footer", algorithm) };
        CompositionRunRequest compiled = Bind(fixture);
        CompositionRunResult executed = await BuildAsync(fixture, workspace, compiled);

        Assert.Equal(CompositionExecutionStatus.Succeeded, executed.Status);
        AssertCompleteFooterBytes([.. expected, .. Convert.FromHexString(expectedHex)], executed.OutputBytes.Span);
    }

    private static (FooterFixture Fixture, byte[] ExpectedPrefix) GoldenFooterFixture(
        TempWorkspace workspace, string caseId, int capacity, bool declaredNaming = false)
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.StandardMerge, caseId);
        Dictionary<string, byte[]> inputs = ReadFooterGoldenInputs(goldenCase, CanonicalGoldenTestData.Root);
        inputs["dp-input"] = PadFooterGolden(inputs["dp-input"], capacity);
        string ic = goldenCase.GetProperty("ic").GetString()!;
        string layout = ic.ToLowerInvariant() + "-standard-merge-" + (capacity / 1024).ToString(System.Globalization.CultureInfo.InvariantCulture) + "k";
        return (CreateFooterFixture(workspace, capacity, layout, inputs.ContainsKey("ldc-input"),
            icId: ic, goldenInputs: inputs, declaredNaming: declaredNaming), ReadFooterExpected(goldenCase, capacity, CanonicalGoldenTestData.Root));
    }

    private static Dictionary<string, byte[]> ReadFooterGoldenInputs(JsonElement goldenCase, string root)
    {
        return goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .ToDictionary(static artifact => artifact.GetProperty("artifactId").GetString()!,
                artifact => File.ReadAllBytes(RepositoryPaths.ManifestPath(root, artifact)), StringComparer.Ordinal);
    }

    private static byte[] ReadFooterExpected(JsonElement goldenCase, int capacity, string root)
    {
        JsonElement artifact = CanonicalGoldenTestData.Artifact(goldenCase, "expected-output");
        return PadFooterGolden(File.ReadAllBytes(RepositoryPaths.ManifestPath(root, artifact)), capacity);
    }

    private static byte[] PadFooterGolden(byte[] original, int capacity)
    {
        Assert.True(capacity >= original.Length);
        return [.. original, .. Enumerable.Repeat((byte)0xFF, capacity - original.Length)];
    }

    private static void AssertCompleteFooterBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        IReadOnlyList<ByteRange> differences = ByteDiff.FindChangedRanges(expected, actual);
        TestContext.Current.TestOutputHelper!.WriteLine("output-image differences: " + string.Join(", ", differences));
        Assert.Empty(differences);
        Assert.Equal(expected.ToArray(), actual.ToArray());
    }
}
