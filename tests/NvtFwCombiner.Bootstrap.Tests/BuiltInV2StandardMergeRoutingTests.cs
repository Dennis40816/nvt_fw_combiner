using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Runtime-routing evidence for hash-anchored built-in V2 Standard Merge bundles.</summary>
public sealed class BuiltInV2StandardMergeRoutingTests
{
    /// <summary>
    /// Every released Standard Merge route can read the TP source view from a complete
    /// canonical FlashCode without changing the independently approved final bytes.
    /// </summary>
    [Theory]
    [InlineData("NT51917", "51927", "nt51927-gen-flash")]
    [InlineData("NT51919", "51929", "nt51929-gen-flash")]
    [InlineData("NT51923", "51923", "nt51923-gen-flash")]
    [InlineData("NT51926", "51926", "nt51926-gen-flash")]
    [InlineData("NT51927", "51927", "nt51927-gen-flash")]
    [InlineData("NT51928", "51928", "nt51928-gen-flash")]
    [InlineData("NT51929", "51929", "nt51929-gen-flash")]
    [InlineData("NT51932", "51929", "nt51929-gen-flash")]
    [InlineData("NT51950", "51950", "51950-dp-256k")]
    [InlineData("NT51951", "51951", "51951-dp-512k")]
    public async Task ReleasedStandardMergeAcceptsCanonicalFlashCodeInTpSlot(
        string icId,
        string canonicalReferenceIc, string caseId)
    {
        JsonElement goldenCase =
            V2StandardMergeGoldenTestSupport.ReadGoldenCase(canonicalReferenceIc, caseId);
        Dictionary<string, byte[]> inputs =
            V2StandardMergeGoldenTestSupport.ReadInputs(goldenCase.GetProperty("inputs"));
        byte[] expectedOutput =
            V2StandardMergeGoldenTestSupport.ReadManifestFile(goldenCase.GetProperty("expectedOutput"));
        inputs[CompositionAddressSpaceIds.TpInput] = expectedOutput;
        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            icId is "NT51950" or "NT51951"
                ? inputs[CompositionAddressSpaceIds.DpInput].LongLength
                : null,
            inputs.Keys,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(compiled, string.Join(Environment.NewLine, issues.Select(static issue => issue.Message)));
        Assert.Empty(issues);
        CompiledComposition artifact = Assert.IsType<CompiledComposition>(composition);
        CompositionRunResult result = await V2StandardMergeGoldenTestSupport.PreviewAsync(
            artifact,
            inputs);

        V2StandardMergeGoldenTestSupport.AssertSuccessfulGoldenOutput(
            result,
            artifact,
            expectedOutput);
    }

    /// <summary>The complete built-in publication remains loadable after Standard Merge naming changes.</summary>
    [Fact]
    public async Task BuiltInCatalogLoadsAfterStandardMergeNamingUpgrade()
    {
        BuiltInFirmwareCatalogBindings bindings = CompositionHostServices.CreateBuiltInFirmwareSource().CreateCatalogBindings().Require();
        CanonicalCapabilityPolicySnapshot policy = bindings.LoadPolicy();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveDynamic = bindings.CreateDynamicRouteResolver();
        string[] drift =
        [
            .. policy.Routes.Select(route =>
            {
                string current = bindings.IsDynamicRoute(route.Identity)
                    ? resolveDynamic(route.Identity).CapabilityFingerprint
                    : bindings.ResolveCompiledRoute(route.Identity).CapabilityFingerprint;
                return (route, current);
            })
            .Where(static item => !StringComparer.Ordinal.Equals(
                item.route.CapabilityFingerprint,
                item.current))
            .Select(static item =>
                $"{item.route.Identity.RouteId}|{item.route.CapabilityFingerprint}|{item.current}"),
        ];
        Assert.True(drift.Length == 0, string.Join(Environment.NewLine, drift));

        var host = new IsolatedBootstrapTestHost();
        CapabilityCatalogReloadResult? result = null;
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in
            host.Services.CanonicalCatalogLoader.LoadAsync(
                TestContext.Current.CancellationToken))
        {
            result = update.Result ?? result;
        }

        CapabilityCatalogReloadResult terminal = Assert.IsType<CapabilityCatalogReloadResult>(result);
        Assert.True(
            terminal.Succeeded,
            string.Join(Environment.NewLine, terminal.Issues.Select(static issue =>
                $"{issue.Code}: {issue.Message} [{issue.Subject}]")));
    }

    /// <summary>NT51928 selects its LDC-capable map only when the optional LDC slot is selected.</summary>
    [Fact]
    public void Nt51928StandardMergeLdcSelectionResolvesThe512KVariant()
    {
        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            "NT51928",
            dpInputLength: null,
            [
                CompositionAddressSpaceIds.DpInput,
                CompositionAddressSpaceIds.TpInput,
                CompositionAddressSpaceIds.LdcInput,
            ],
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(compiled, string.Join(Environment.NewLine, issues.Select(static issue => issue.Message)));
        Assert.Empty(issues);
        CompiledComposition artifact = Assert.IsType<CompiledComposition>(composition);
        Assert.Equal(0x80000, artifact.Plan.OutputInitialization.Capacity);
        Assert.Equal(
            [CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.LdcInput, CompositionAddressSpaceIds.TpInput],
            artifact.Plan.RequiredInputAddressSpaceIds.Order(StringComparer.Ordinal));
        CompiledInputSelectionGroup group = Assert.Single(artifact.V2Details.InputContract.SelectionGroups);
        Assert.Equal("ldc-selection", group.GroupId);
        Assert.Equal([CompositionAddressSpaceIds.LdcInput], group.ApplicableMemberSlotIds);
        Assert.Equal([CompositionAddressSpaceIds.LdcInput], group.SelectedSlotIds);
        Assert.Empty(group.NotApplicableReasons);
    }

    /// <summary>Exact byte oracles cover the no-LDC 256-KiB and selected-LDC 512-KiB Standard Merge variants.</summary>
    [Theory]
    [InlineData("NT51928", false, 0x40000)]
    [InlineData("NT51928", true, 0x80000)]
    [InlineData(" 51928 ", false, 0x40000)]
    public async Task Nt51928StandardMergeBuildsTheSelectedCapacityWithoutImplicitLdcAsync(
        string icId,
        bool selectLdc,
        int expectedCapacity)
    {
        using var workspace = TempWorkspace.Create($"nfc-nt51928-standard-{expectedCapacity:X}");
        byte[] tp = CreatePattern(0x40000, 0x31);
        StampValidSingleIcFirmwareConfig(tp);
        byte[] dp = CreatePattern(expectedCapacity, 0x72);
        byte[] ldc = CreatePattern(0x80000, 0xB5);
        string outputPath = workspace.PathFor("output.bin");
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.TpInput] = workspace.Write("tp.bin", tp),
            [CompositionAddressSpaceIds.DpInput] = workspace.Write("dp.bin", dp),
        };
        if (selectLdc)
        {
            slotPaths[CompositionAddressSpaceIds.LdcInput] = workspace.Write("ldc.bin", ldc);
        }

        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            icId,
            slotPaths,
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        byte[] expected = new byte[expectedCapacity];
        Array.Fill(expected, (byte)0xFF);
        tp.AsSpan(0, 0x35000).CopyTo(expected.AsSpan(0, 0x35000));
        dp.AsSpan(0x3C000, 0x4000).CopyTo(expected.AsSpan(0x3C000, 0x4000));
        if (selectLdc)
        {
            ldc.AsSpan(0x40000, 0x22000).CopyTo(expected.AsSpan(0x40000, 0x22000));
        }

        Assert.Equal(expected, File.ReadAllBytes(outputPath));
    }

    /// <summary>Verifies the second bundle reaches the shared engine with original input trace names.</summary>
    [Fact]
    public async Task Nt51929WorkbenchPreviewUsesTrustedV2InputBindings()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x40000];
        dp[0] = 0x11;
        tp[0x7000] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("nt51929-dp.bin", dp);
        string tpPath = workspace.Write("nt51929-tp.bin", tp);

        var progress = new CompositionRunProgressFeed();
        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            "NT51929",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["dp-input"] = dpPath,
                ["tp-input"] = tpPath,
            },
            build: false,
            TestContext.Current.CancellationToken,
            progress: progress);
        List<CompositionRunProgressSnapshot> snapshots = [];
        await foreach (CompositionRunProgressSnapshot snapshot in
            progress.ReadAllAsync(TestContext.Current.CancellationToken))
        {
            snapshots.Add(snapshot);
        }

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.True(progress.IsAttached);
        Assert.Equal(
            [
                CompositionRunPhase.Preparing,
                CompositionRunPhase.ReadingInputs,
                CompositionRunPhase.ExecutingComposition,
                CompositionRunPhase.ValidatingOutput,
                CompositionRunPhase.PreparingReport,
            ],
            snapshots.Select(static snapshot => snapshot.CurrentPhase));
        Assert.Equal(0x40000, result.OutputSize);
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Equal("nt51929-standard-merge-gen-flash", report.RootElement.GetProperty("ProfileId").GetString());
        Assert.Equal(
            ["nt51929-dp.bin", "nt51929-tp.bin"],
            report.RootElement.GetProperty("Inputs")
                .EnumerateArray()
                .Select(static input => input.GetProperty("OriginalFileName").GetString())
                .Order(StringComparer.Ordinal));
    }

    // The NT51951 512k and 1024k plans paste the optional LDC windows. Their access reason is the one declared
    // difference from the V2 bundle (IcRuleRouteComparisonTests.LdcPasteAccessReason); every other field matches.

    private static void StampValidSingleIcFirmwareConfig(byte[] tp)
    {
        const int backupStart = 0x1000;
        const byte version = 0x81;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = version;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~version);
        tp[backupStart + FirmwareConfigLayout.ChipNumberOffset] = 1;
        "\0NVT"u8.CopyTo(tp.AsSpan(backupStart + 0xFFC));
    }

    private static byte[] CreatePattern(int length, byte salt)
    {
        byte[] bytes = new byte[length];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] = unchecked((byte)(salt + (index * 37)));
        }

        return bytes;
    }

}
