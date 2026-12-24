// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Model = NvtFwCombiner.Bootstrap.Tests.CtrlRamPostbuildModel;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Proves that each CtrlRAM file the user selects reaches the output. The owner CtrlRAM files already sit in the
/// owner image that serves as Base, so only made-up files can show a slot that is silently ignored. These tests
/// are synthetic and are not Golden evidence. The CRC words are calculated here, not read from the output.
/// </summary>
public sealed class CtrlRamReplaceSyntheticPayloadTests
{
    private const string Expected = "expected-final-output";
    private const string ExpectedSingle = "expected-final-output-single";
    private const string Expected0723 = "andes-0723-expected-final-output";
    private const string ExpectedFlash = "owner-expected-complete-flash-output";
    private const string SelfBase = "reference-base";
    private const string MarchBase = "march-reference-for-diffnf-preservation";
    private const string TpBase = "standard-merge-tp-input";
    private const string TpOverlayBase = "standard-merge-tp-overlay-and-ctrlram-reference-recipe";

    // The NT51927 self-derived cases have no TP firmware file, so their Base is cut at the TP end.
    private const string TpPartOfReference = "tp-part-of-reference-base";
    private const int Nt51927TpEnd = 0x35000;

    private const string Cascade = "cascade";
    private const string Single = "single";

    private const string Nt51923Single = "nt51923-fw141-single-auto-prj-662-20260717";
    private const string Nt51923Cascade = "nt51923-fw141-cascade3-auto-prj-734-20260717";
    private const string Nt51926Single141 = "nt51926-fw141-single-auto-prj-747-20260717";
    private const string Nt51926Cascade141 = "nt51926-fw141-cascade2-auto-prj-597-20260717";
    private const string Nt51926Single200 = "nt51926-fw200-single-auto-prj-597-20260718";
    private const string Nt51926Cascade200 = "nt51926-fw200-cascade3-auto-prj-597-20260718";
    private const string Nt51927Single = "nt51927-fw141-single-auto-prj-529-20260717";
    private const string Nt51927TwoChip = "nt51927-2chip-self-20260705";
    private const string Nt51927ThreeChip = "nt51927-3chip-self-20260705";
    private const string Nt51929Single = "nt51929-fw200-single-auto-prj-594-20260717";
    private const string Nt51932Three = "nt51932-fw200-cascade3-auto-prj-525-20260718";
    private const string Nt51932Four = "nt51932-diffdlm-nf-mask-cascade4-20260727";
    private const string Nt51950Single = "nt51950-fw200-single-auto-prj-676-20260717";
    private const string Nt51951Single = "nt51951-fw200-single-auto-prj-695-20260718";
    private const string Nt51951Cascade = "nt51951-fw200-cascade2-auto-prj-599-20260731";

    /// <summary>Each made-up slot file lands where the postbuild puts the owner file of that slot.</summary>
    [Theory]
    [InlineData("NT51923", Single, "nt51923-fw141", Nt51923Single, Expected, Expected)]
    [InlineData("NT51923", Single, "nt51923-fw141", Nt51923Single, Expected, TpBase)]
    [InlineData("NT51923", Cascade, "nt51923-fw141", Nt51923Cascade, Expected, Expected)]
    [InlineData("NT51923", Cascade, "nt51923-fw141", Nt51923Cascade, Expected, TpBase)]
    [InlineData("NT51926", Single, "nt51926-fw141", Nt51926Single141, Expected, Expected)]
    [InlineData("NT51926", Single, "nt51926-fw141", Nt51926Single141, Expected, TpBase)]
    [InlineData("NT51926", Cascade, "nt51926-fw141", Nt51926Cascade141, Expected, Expected)]
    [InlineData("NT51926", Cascade, "nt51926-fw141", Nt51926Cascade141, Expected, TpBase)]
    [InlineData("NT51926", Single, "nt51926-fw200", Nt51926Single200, Expected, Expected)]
    [InlineData("NT51926", Single, "nt51926-fw200", Nt51926Single200, Expected, TpBase)]
    [InlineData("NT51926", Cascade, "nt51926-fw200", Nt51926Cascade200, Expected, Expected)]
    [InlineData("NT51926", Cascade, "nt51926-fw200", Nt51926Cascade200, Expected, TpBase)]
    [InlineData("NT51927", Single, "nt51927-single", Nt51927Single, Expected, Expected)]
    [InlineData("NT51927", Single, "nt51927-single", Nt51927Single, Expected, TpBase)]
    [InlineData("NT51917", Single, "nt51927-single", Nt51927Single, Expected, Expected)]
    [InlineData("NT51917", Single, "nt51927-single", Nt51927Single, Expected, TpBase)]
    [InlineData("NT51927", "2", "nt51927-twochip", Nt51927TwoChip, SelfBase, SelfBase)]
    [InlineData("NT51927", "2", "nt51927-twochip", Nt51927TwoChip, SelfBase, TpPartOfReference)]
    [InlineData("NT51917", "2", "nt51927-twochip", Nt51927TwoChip, SelfBase, SelfBase)]
    [InlineData("NT51917", "2", "nt51927-twochip", Nt51927TwoChip, SelfBase, TpPartOfReference)]
    [InlineData("NT51927", "3", "nt51927-threechip", Nt51927ThreeChip, SelfBase, SelfBase)]
    [InlineData("NT51927", "3", "nt51927-threechip", Nt51927ThreeChip, SelfBase, TpPartOfReference)]
    [InlineData("NT51917", "3", "nt51927-threechip", Nt51927ThreeChip, SelfBase, SelfBase)]
    [InlineData("NT51917", "3", "nt51927-threechip", Nt51927ThreeChip, SelfBase, TpPartOfReference)]
    [InlineData("NT51929", Single, "nt51929-fw200", Nt51929Single, ExpectedSingle, ExpectedSingle)]
    [InlineData("NT51929", Single, "nt51929-fw200", Nt51929Single, ExpectedSingle, TpBase)]
    [InlineData("NT51919", Single, "nt51929-fw200", Nt51929Single, ExpectedSingle, ExpectedSingle)]
    [InlineData("NT51919", Single, "nt51929-fw200", Nt51929Single, ExpectedSingle, TpBase)]
    [InlineData("NT51932", IcNumberSelectionTokens.CascadeTwoToEight, "nt51932-fw200-three", Nt51932Three, Expected, Expected)]
    [InlineData("NT51932", IcNumberSelectionTokens.CascadeTwoToEight, "nt51932-fw200-three", Nt51932Three, Expected, TpBase)]
    [InlineData("NT51932", IcNumberSelectionTokens.CascadeTwoToEight, "nt51932-fw200-four", Nt51932Four, Expected0723, MarchBase)]
    [InlineData("NT51950", Single, "nt51950-fw200", Nt51950Single, Expected, Expected)]
    [InlineData("NT51950", Single, "nt51950-fw200", Nt51950Single, Expected, TpBase)]
    [InlineData("NT51951", Single, "nt51950-fw200", Nt51951Single, Expected, Expected)]
    [InlineData("NT51951", Single, "nt51950-fw200", Nt51951Single, Expected, TpBase)]
    [InlineData("NT51951", Cascade, "nt51951-fw1x-cascade", Nt51951Cascade, ExpectedFlash, ExpectedFlash)]
    [InlineData("NT51951", Cascade, "nt51951-fw1x-cascade", Nt51951Cascade, ExpectedFlash, TpOverlayBase)]
    [InlineData("NT51950", Cascade, "nt51951-fw1x-cascade", Nt51951Cascade, ExpectedFlash, ExpectedFlash)]
    [InlineData("NT51950", Cascade, "nt51951-fw1x-cascade", Nt51951Cascade, ExpectedFlash, TpOverlayBase)]
    // NT51919 and NT51929 cascade and NT51932 single have no owner case of their own. Their Base is the owner image of
    // the same family with the same shape (NT51932 three chips, NT51929 single chip), not a sample of that IC.
    [InlineData("NT51919", IcNumberSelectionTokens.CascadeTwoToEight, "nt51932-fw200-three", Nt51932Three, Expected, Expected)]
    [InlineData("NT51929", IcNumberSelectionTokens.CascadeTwoToEight, "nt51932-fw200-three", Nt51932Three, Expected, Expected)]
    [InlineData("NT51932", Single, "nt51929-fw200", Nt51929Single, ExpectedSingle, ExpectedSingle)]
    public async Task EverySlotFileReachesItsOwnerPositionAsync(
        string icId, string number, string layout, string caseId, string ownerRole, string baseRole)
    {
        Assert.True(OperatingSystem.IsWindows(), "The registered legacy Combiner requires the Windows host gate.");
        Model.Step[] steps = Model.Layout(layout);
        if (number == Single)
        {
            steps = Model.WithoutSlot(steps, Model.Diff);
        }

        bool cutAtTpEnd = baseRole == TpPartOfReference;
        (byte[] ownerImage, Dictionary<string, byte[]> ownerFiles, string basePath) =
            ReadOwnerCase(caseId, ownerRole, cutAtTpEnd ? SelfBase : baseRole, Model.Slots(steps));
        steps = Model.AssertOwnerImageAgrees(ownerImage, ownerFiles, steps);
        Dictionary<string, byte[]> synthetic = MadeUpFiles(caseId, ownerFiles);

        using var workspace = TempWorkspace.Create("nfc-ctrlram-synthetic");
        if (cutAtTpEnd)
        {
            basePath = workspace.Write("base-tp-part.bin", File.ReadAllBytes(basePath)[..Nt51927TpEnd]);
        }

        byte[] expected = Model.Apply(File.ReadAllBytes(basePath), synthetic, steps);
        byte[] actual = await BuildAsync(workspace, icId, number, basePath, synthetic);

        AssertSameImage(expected, actual);
    }

    internal static Dictionary<string, byte[]> MadeUpFiles(string caseId, IReadOnlyDictionary<string, byte[]> ownerFiles)
    {
        return ownerFiles.ToDictionary(
            static pair => pair.Key,
            pair => SyntheticPayload.Create(pair.Value.Length, caseId + "/" + pair.Key),
            StringComparer.Ordinal);
    }

    internal static async Task<byte[]> BuildAsync(
        TempWorkspace workspace,
        string icId,
        string number,
        string basePath,
        IReadOnlyDictionary<string, byte[]> files)
    {
        var slotPaths = files.ToDictionary(
            static pair => pair.Key,
            pair => workspace.Write(icId + "-" + pair.Key + ".bin", pair.Value),
            StringComparer.Ordinal);
        slotPaths[CompositionSlotIds.ReplaceBase] = basePath;
        string outputPath = workspace.PathFor(icId + "-synthetic-output.bin");
        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            icId,
            number,
            ExperienceIds.CtrlRamReplace,
            slotPaths,
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        return File.ReadAllBytes(outputPath);
    }

    internal static (byte[] OwnerImage, Dictionary<string, byte[]> Files, string BasePath) ReadOwnerCase(
        string caseId, string ownerRole, string baseRole, IReadOnlyCollection<string> slots)
    {
        JsonElement ownerCase = ownerRole == SelfBase
            ? CanonicalGoldenTestData.LoadDirectEvidenceCase("ctrlram-replace", caseId)
            : CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement[] artifacts = [.. ownerCase.GetProperty("artifacts").EnumerateArray()];
        Dictionary<string, byte[]> files = slots.ToDictionary(
            static slot => slot,
            slot => File.ReadAllBytes(PathOf(artifacts.Single(artifact => SlotOf(artifact, slots) == slot))),
            StringComparer.Ordinal);
        byte[] ownerImage = File.ReadAllBytes(PathOf(artifacts.Single(artifact => Role(artifact) == ownerRole)));
        return (ownerImage, files, PathOf(artifacts.Single(artifact => Role(artifact) == baseRole)));

        static string Role(JsonElement artifact)
        {
            return artifact.TryGetProperty("sourceRole", out JsonElement role) ? role.GetString()! : string.Empty;
        }

        static string PathOf(JsonElement artifact)
        {
            return RepositoryPaths.ManifestPath(CanonicalGoldenTestData.Root, artifact);
        }
    }

    internal static void AssertSameImage(byte[] expected, byte[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        string differences = DifferentRanges(expected, actual);
        Assert.True(differences.Length == 0, "Differs at " + differences);
    }

    // The self-derived cases name the slot. The other cases keep the owner's file name.
    private static string? SlotOf(JsonElement artifact, IReadOnlyCollection<string> slots)
    {
        if (artifact.TryGetProperty("slotId", out JsonElement slotId))
        {
            return slotId.GetString();
        }

        string? fileName = artifact.TryGetProperty("originalFileName", out JsonElement name) ? name.GetString() : null;
        return fileName switch
        {
            "Normal_Ctrlram.bin" => slots.Contains(Model.NormalMaster) ? Model.NormalMaster : Model.Normal,
            "MP_Ctrlram.bin" => slots.Contains(Model.MpMaster) ? Model.MpMaster : Model.Mp,
            "VN_Ctrlram.bin" => Model.Vn,
            "NF_Ctrlram.bin" => Model.Nf,
            "DiffDLM.bin" => Model.Diff,
            _ => null,
        };
    }

    // Offsets and lengths only: firmware bytes must never reach a public log.
    private static string DifferentRanges(byte[] expected, byte[] actual)
    {
        List<string> ranges = [];
        for (int index = 0; index < expected.Length; index++)
        {
            if (expected[index] == actual[index])
            {
                continue;
            }

            int start = index;
            while (index + 1 < expected.Length && expected[index + 1] != actual[index + 1])
            {
                index++;
            }

            ranges.Add(FormattableString.Invariant($"0x{start:X}+0x{index - start + 1:X}"));
        }

        return string.Join(" ", ranges);
    }
}
