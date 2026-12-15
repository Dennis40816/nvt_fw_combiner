// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks public Standard Merge input lengths and optional captures.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    /// <summary>Public Standard routes refuse a TP longer than DP with both lengths in the message.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-256k", 0x40000)]
    [InlineData("NT51950", "nt51950-standard-merge-512k", 0x80000)]
    [InlineData("NT51950", "nt51950-standard-merge-1024k", 0x100000)]
    [InlineData("NT51951", "nt51951-standard-merge-256k", 0x40000)]
    [InlineData("NT51951", "nt51951-standard-merge-512k", 0x80000)]
    [InlineData("NT51951", "nt51951-standard-merge-1024k", 0x100000)]
    public void PublicCapturedLongTpIsRefused(string icId, string layout, int dpLength)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(layout);
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.StandardMerge, "selector-free", layout);
        FirmwareArtifactPayload[] captures = [new("dp-input", new byte[dpLength]), new("tp-input", new byte[dpLength + 1])];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = compiler.CompileMapBoundPublication(identity,
            dpLength, captures, ["dp-input", "tp-input"], null, null);

        _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result);
        CompositionIssue issue = Assert.Single(result.GetIssues(), static issue => issue.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        Assert.Equal(FormattableString.Invariant(
            $"DP must be the longest input: DP effective length = 0x{dpLength:X} bytes; TP effective length = 0x{dpLength + 1:X} bytes."), issue.Message);
    }

    /// <summary>An unselected optional capture cannot change the public plan, extent or complete output.</summary>
    [Theory]
    [InlineData("nt51951-standard-merge-512k", 0x80000)]
    [InlineData("nt51951-standard-merge-1024k", 0x100000)]
    public void PublicDpLengthIgnoresUnselectedOptionalCapture(string layout, int dpLength)
    {
        ArgumentNullException.ThrowIfNull(layout);
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", layout);
        byte[] dp = new byte[dpLength];
        Array.Fill(dp, (byte)0xFF);
        dp[0] = 3;
        byte[] tp = new byte[0x37000];
        Array.Fill(tp, (byte)0xFF);
        tp[0xA000] = 5;
        byte[] ldc = new byte[0x120000];
        FirmwareArtifactPayload[] captures = [new("dp-input", dp), new("tp-input", tp), new("ldc-input", ldc)];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CanonicalCompiledRoute baseline = compiler.CompileMapBoundPublication(identity, dpLength, captures[..2],
            ["dp-input", "tp-input"], null, null).Require();
        CanonicalCompiledRoute actual = compiler.CompileMapBoundPublication(identity, dpLength, captures,
            ["dp-input", "tp-input"], null, null).Require();

        Assert.Empty(NeutralPlanComparison.Compare(baseline.Composition.Plan, actual.Composition.Plan));
        Assert.Equal(dpLength, actual.Composition.Plan.OutputInitialization.Capacity);
        Assert.DoesNotContain(actual.Composition.Plan.OrderedOperations, static operation => operation.SourceSpaceId == "ldc-input");
        Assert.DoesNotContain(actual.Composition.Plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input");
        byte[] expected = [.. dp];
        tp.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        CompositionExecutionResult result = CompositionEngine.Execute(actual.Composition.Plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["dp-input"] = dp, ["tp-input"] = tp }));
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }
}
