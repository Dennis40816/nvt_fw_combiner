// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleGoldenExecutionTests;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Synthetic AB acceptance evidence through Customized Merge; not firmware Golden evidence.</summary>
public sealed class GeneralMergeAbSyntheticTests
{
    /// <summary>Declared AB capacities, bank B starts and bank-relative headers from IC layouts and facts.</summary>
    public static TheoryData<string, int, int, int> AbCases => new()
    {
        { "NT51919", 0x80000, 0x40000, 0x7100 },
        { "NT51929", 0x80000, 0x40000, 0x7100 },
        { "NT51932", 0x80000, 0x40000, 0x7100 },
        { "NT51950", 0x80000, 0x40000, 0xA100 },
        { "NT51950", 0x100000, 0x80000, 0xA100 },
        { "NT51950", 0x100000, 0x40000, 0xA100 },
        { "NT51951", 0x100000, 0x80000, 0xA100 },
        { "NT51951", 0x100000, 0x40000, 0xA100 },
    };

    /// <summary>Both public hosts preserve explicit AB slices, fill, headers and CRC bytes without processing.</summary>
    [Theory]
    [MemberData(nameof(AbCases))]
    public async Task CustomizedMergeBuildsSyntheticAbWithOnlyUserBytes(
        string icId, int capacity, int bankB, int header)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using var workspace = TempWorkspace.Create("synthetic-customized-merge-ab");
        byte[] a = SyntheticBank(bankB + 0x20, 17);
        byte[] b = SyntheticBank(bankB + 0x20, 83);
        string aPath = workspace.Write("synthetic-a.bin", a);
        string bPath = workspace.Write("synthetic-b.bin", b);
        string appOutput = workspace.PathFor("application.bin");
        string cliOutput = workspace.PathFor("cli.bin");
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft(Hex(capacity),
        [
            Mapping("a-prefix", aPath, 0x10, 0, header + 0x20),
            Mapping("a-tail", aPath, 0x10 + header + 0x28, header + 0x28, bankB - header - 0x28),
            Mapping("b-prefix", bPath, 0x20, bankB, header + 0x10),
            Mapping("b-tail", bPath, 0x20 + header + 0x20, bankB + header + 0x20, bankB - header - 0x20),
        ], "0xD6");
        byte[] expected = AbOracle(a, b, capacity, bankB, header);

        CompositionRunResult app = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(
            BootstrapTestHost.Canonical, icId, draft, build: true,
            TestContext.Current.CancellationToken, appOutput);
        CliRunResult cli = await CliTestHarness.RunAsync(
        [
            "customized-merge", "build", "--profile", icId, "--size", Hex(capacity), "--fill", "0xD6",
            "--mapping", $"0x10+0x0+{Hex(header + 0x20)}={aPath}",
            "--mapping", $"{Hex(0x10 + header + 0x28)}+{Hex(header + 0x28)}+{Hex(bankB - header - 0x28)}={aPath}",
            "--mapping", $"0x20+{Hex(bankB)}+{Hex(header + 0x10)}={bPath}",
            "--mapping", $"{Hex(0x20 + header + 0x20)}+{Hex(bankB + header + 0x20)}+{Hex(bankB - header - 0x20)}={bPath}",
            "--output", cliOutput,
        ], TestContext.Current.CancellationToken);

        Assert.True(app.Succeeded, CompositionExecutionTestSupport.FormatIssues(app.Report.Issues));
        Assert.Equal(0, cli.ExitCode);
        GoldenAssert.AssertEqualsGolden(expected, app.OutputBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(expected, ReadPath(appOutput));
        GoldenAssert.AssertEqualsGolden(expected, ReadPath(cliOutput));
        GoldenAssert.AssertEqualsGolden(a, ReadPath(aPath));
        GoldenAssert.AssertEqualsGolden(b, ReadPath(bPath));
        (string, ByteRange)[] expectedRanges =
        [
            (CompositionAddressSpaceIds.OutputImage, new ByteRange(0, header + 0x20)),
            (CompositionAddressSpaceIds.OutputImage, new ByteRange(header + 0x28, bankB - header - 0x28)),
            (CompositionAddressSpaceIds.OutputImage, new ByteRange(bankB, header + 0x10)),
            (CompositionAddressSpaceIds.OutputImage, new ByteRange(bankB + header + 0x20, bankB - header - 0x20)),
        ];
        Assert.Equal(expectedRanges,
            app.Report.Mutations.Select(static mutation => (mutation.TargetSpaceId, mutation.TargetRange)));
        Assert.Equal(4, app.Report.Operations.Count);
        Assert.All(app.Report.Operations, static operation =>
        {
            Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind);
            Assert.Empty(operation.ExecutedCommands);
        });
    }

    /// <summary>Overlaps inside B and spanning the A/B boundary refuse admission and CLI delivery for every layout.</summary>
    [Theory]
    [MemberData(nameof(AbCases))]
    public async Task CustomizedMergeRefusesSyntheticAbOverlapsWithoutOutput(
        string icId, int capacity, int bankB, int header)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using var workspace = TempWorkspace.Create("synthetic-customized-merge-ab-overlap");
        byte[] source = SyntheticBank(0x20, 43);
        string path = workspace.Write("synthetic-ab.bin", source);
        await AssertOverlapRefusedAsync(workspace, icId, capacity, path, bankB + header, bankB + header + 2, "inside-b");
        await AssertOverlapRefusedAsync(workspace, icId, capacity, path, bankB - 4, bankB - 2, "across-boundary");
        GoldenAssert.AssertEqualsGolden(source, ReadPath(path));
    }

    private static async Task AssertOverlapRefusedAsync(TempWorkspace workspace, string icId,
        int capacity, string source, int first, int second, string name)
    {
        string output = workspace.PathFor(name + ".bin");
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft(Hex(capacity),
        [
            Mapping("first", source, 0, first, 8),
            Mapping("second", source, 8, second, 8),
        ], "0xD6");
        GeneralAuthoringSessionPreparation app = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            BootstrapTestHost.Canonical, icId, draft, TestContext.Current.CancellationToken);
        CliRunResult cli = await CliTestHarness.RunAsync(
        [
            "customized-merge", "build", "--profile", icId, "--size", Hex(capacity), "--fill", "0xD6",
            "--mapping", $"0x0+{Hex(first)}+0x8={source}",
            "--mapping", $"0x8+{Hex(second)}+0x8={source}",
            "--output", output,
        ], TestContext.Current.CancellationToken);

        Assert.False(app.Succeeded);
        Assert.Null(app.AcceptedSession);
        Assert.Equal(GeneralAuthoringIssueCodes.TargetIntersection, Assert.Single(app.Issues).Code);
        Assert.NotEqual(0, cli.ExitCode);
        Assert.Contains(GeneralAuthoringIssueCodes.TargetIntersection, cli.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    private static AuthoringMappingState Mapping(string id, string path, int start, int target, int length)
    {
        return GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            id, path, Hex(start), Hex(target), Hex(length));
    }

    private static string Hex(int value)
    {
        return "0x" + value.ToString("X", CultureInfo.InvariantCulture);
    }

    private static byte[] SyntheticBank(int length, int seed)
    {
        return [.. Enumerable.Range(0, length).Select(index => (byte)(((index * 7) + seed) % 251))];
    }

    // Independent full-output oracle: no planner, executor, profile compiler or draft mappings.
    // Header gaps deliberately leave CRC/descriptor bytes at fill in each bank; all other bytes
    // (including CRCs and relocation fields) retain their raw synthetic source values.
    private static byte[] AbOracle(byte[] a, byte[] b, int capacity, int bankB, int header)
    {
        byte[] expected = new byte[capacity];
        for (int address = 0; address < capacity; address++)
        {
            expected[address] = address < bankB
                ? (address >= header + 0x20 && address < header + 0x28 ? (byte)0xD6 : a[address + 0x10])
                : (address >= 2 * bankB || (address >= bankB + header + 0x10 && address < bankB + header + 0x20)
                    ? (byte)0xD6
                    : b[address - bankB + 0x20]);
        }
        return expected;
    }
}
