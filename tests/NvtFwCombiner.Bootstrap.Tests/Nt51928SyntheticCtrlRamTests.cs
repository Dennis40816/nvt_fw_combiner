// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Model = NvtFwCombiner.Bootstrap.Tests.CtrlRamPostbuildModel;
using Synthetic = NvtFwCombiner.Bootstrap.Tests.CtrlRamReplaceSyntheticPayloadTests;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// NT51928 is NT51927 plus an LDC part (owner, 2026-12-24). With the same made-up CtrlRAM files the NT51927 output
/// must be the image the test calculates, the NT51928 TP part must equal it, and everything behind the TP part must
/// stay as in the Base. These tests are synthetic and are not Golden evidence.
/// </summary>
public sealed class Nt51928SyntheticCtrlRamTests
{
    private const int TpEnd = 0x35000;
    private const int DpStart = 0x3C000;
    private const int LdcStart = 0x40000;
    private const int LdcEnd = 0x62000;
    private const int FlashLength = 0x80000;

    /// <summary>The TP part follows NT51927 and the DP and LDC parts are kept.</summary>
    [Theory]
    [InlineData("single", "nt51927-single", "nt51927-fw141-single-auto-prj-529-20260717", "expected-final-output", false)]
    [InlineData("single", "nt51927-single", "nt51927-fw141-single-auto-prj-529-20260717", "expected-final-output", true)]
    [InlineData("2", "nt51927-twochip", "nt51927-2chip-self-20260705", "reference-base", false)]
    [InlineData("2", "nt51927-twochip", "nt51927-2chip-self-20260705", "reference-base", true)]
    [InlineData("3", "nt51927-threechip", "nt51927-3chip-self-20260705", "reference-base", false)]
    [InlineData("3", "nt51927-threechip", "nt51927-3chip-self-20260705", "reference-base", true)]
    public async Task TpPartEqualsNt51927AndTheRestStaysAsync(
        string number, string layout, string caseId, string ownerRole, bool tpOnly)
    {
        Assert.True(OperatingSystem.IsWindows(), "The registered legacy Combiner requires the Windows host gate.");
        Model.Step[] steps = Model.Layout(layout);
        (byte[] ownerImage, Dictionary<string, byte[]> ownerFiles, string basePath) =
            Synthetic.ReadOwnerCase(caseId, ownerRole, ownerRole, Model.Slots(steps));
        steps = Model.AssertOwnerImageAgrees(ownerImage, ownerFiles, steps);
        Dictionary<string, byte[]> synthetic = Synthetic.MadeUpFiles(caseId, ownerFiles);
        byte[] tpBase = File.ReadAllBytes(basePath);

        using var workspace = TempWorkspace.Create("nfc-nt51928-synthetic");
        byte[] base51927 = tpOnly ? tpBase[..TpEnd] : tpBase;
        byte[] base51928 = tpOnly ? base51927 : WithNt51928FlashBehindTp(tpBase);
        byte[] output51927 = await Synthetic.BuildAsync(
            workspace, "NT51927", number, workspace.Write("base-51927.bin", base51927), synthetic);
        byte[] output51928 = await Synthetic.BuildAsync(
            workspace, "NT51928", number, workspace.Write("base-51928.bin", base51928), synthetic);

        // Without this, a fault that hits both ICs the same way would still give equal TP parts.
        Synthetic.AssertSameImage(Model.Apply(base51927, synthetic, steps), output51927);
        Assert.Equal(base51928.Length, output51928.Length);
        Synthetic.AssertSameImage(output51927[..TpEnd], output51928[..TpEnd]);
        if (!tpOnly)
        {
            AssertKept(base51928, output51928, "TP tail", TpEnd, DpStart);
            AssertKept(base51928, output51928, "DP", DpStart, LdcStart);
            AssertKept(base51928, output51928, "LDC", LdcStart, LdcEnd);
            AssertKept(base51928, output51928, "tail", LdcEnd, FlashLength);
        }
    }

    // The NT51927 owner image up to the TP end, then the NT51928 owner flash, which holds a real LDC.
    private static byte[] WithNt51928FlashBehindTp(byte[] tpImage)
    {
        byte[] flash = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(
            ExperienceIds.StandardMerge, "51928", "expected-output", caseId: "nt51928-gen-flash"));
        Assert.Equal(FlashLength, flash.Length);
        tpImage.AsSpan(0, TpEnd).CopyTo(flash);
        return flash;
    }

    private static void AssertKept(byte[] baseImage, byte[] output, string part, int start, int endExclusive)
    {
        Assert.True(
            output.AsSpan(start, endExclusive - start).SequenceEqual(baseImage.AsSpan(start, endExclusive - start)),
            "The " + part + " part changed.");
    }
}
