// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Model = NvtFwCombiner.Bootstrap.Tests.CtrlRamPostbuildModel;
using Synthetic = NvtFwCombiner.Bootstrap.Tests.CtrlRamReplaceSyntheticPayloadTests;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// CtrlRAM Replace on an AB image has no owner case. These tests expect each bank to get the made-up files at the
/// positions of a single-image route of the same family, checked against that route's owner image: NT51932 single uses
/// the NT51929 files, the NT51919 and NT51929 cascades use the NT51932 files, and the NT51950 cascade uses the
/// NT51951 files. The 2- and 8-chip cascade steps go beyond that owner image. The B Header addresses stay in bank B,
/// while the header copies keep bank-local addresses, which no owner image checks. The Base is the derived AB image of
/// the runtime closure tests. These tests are synthetic and are not Golden evidence.
/// </summary>
public sealed class CtrlRamAbBankSyntheticTests
{
    private const string Expected = "expected-final-output";
    private const string ExpectedSingle = "expected-final-output-single";
    private const string ExpectedFlash = "owner-expected-complete-flash-output";

    private const string Nt51929Single = "nt51929-fw200-single-auto-prj-594-20260717";
    private const string Nt51932Three = "nt51932-fw200-cascade3-auto-prj-525-20260718";
    private const string Nt51950Single = "nt51950-fw200-single-auto-prj-676-20260717";
    private const string Nt51951Single = "nt51951-fw200-single-auto-prj-695-20260718";
    private const string Nt51951Cascade = "nt51951-fw200-cascade2-auto-prj-599-20260731";

    /// <summary>Both banks receive each slot file and every CRC word of its bank.</summary>
    [Theory]
    [InlineData("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "nt51929-fw200", Nt51929Single, ExpectedSingle)]
    [InlineData("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "nt51929-fw200", Nt51929Single, ExpectedSingle)]
    [InlineData("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "nt51929-fw200", Nt51929Single, ExpectedSingle)]
    [InlineData("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "nt51932-fw200-three", Nt51932Three, Expected)]
    [InlineData("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "nt51932-fw200-three", Nt51932Three, Expected)]
    [InlineData("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "nt51932-fw200-three", Nt51932Three, Expected)]
    [InlineData("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "nt51950-fw200", Nt51950Single, Expected)]
    [InlineData("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "nt51951-fw1x-cascade", Nt51951Cascade, ExpectedFlash)]
    [InlineData("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "nt51950-fw200", Nt51951Single, Expected)]
    [InlineData("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "nt51951-fw1x-cascade", Nt51951Cascade, ExpectedFlash)]
    public async Task BothBanksFollowTheSingleImagePositionsAsync(
        string routeId, string layout, string caseId, string ownerRole)
    {
        Assert.True(OperatingSystem.IsWindows(), "The registered legacy Combiner requires the Windows host gate.");
        using var workspace = TempWorkspace.Create("nfc-ctrlram-ab-synthetic");
        CanonicalFormalRouteRuntimeFixture fixture = CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Single(item => item.RouteId == routeId);
        string icId = fixture.Policy.Identity.IcId;
        bool singleChip = fixture.Policy.Identity.IcCountVariant == "1-ic";
        bool headerAtA000 = icId is "NT51950" or "NT51951";

        Model.Step[] ownerSteps = Model.Layout(layout);
        if (singleChip)
        {
            ownerSteps = Model.WithoutSlot(ownerSteps, Model.Diff);
        }

        (byte[] ownerImage, Dictionary<string, byte[]> ownerFiles, _) =
            Synthetic.ReadOwnerCase(caseId, ownerRole, ownerRole, Model.Slots(ownerSteps));
        ownerSteps = Model.AssertOwnerImageAgrees(ownerImage, ownerFiles, ownerSteps);
        if (headerAtA000)
        {
            AssertOwnerAbImageHoldsTheMovedHeaderCrc();
        }

        foreach (CanonicalFormalRouteRuntimeCase runtimeCase in
            CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, BootstrapTestHost.Services))
        {
            int chipCount = runtimeCase.ExpectedFirmwareConfigChipCount ?? 1;
            Model.Step[] steps = ownerSteps;
            Dictionary<string, byte[]> files = Synthetic.MadeUpFiles(caseId, ownerFiles);
            string basePath = runtimeCase.SlotPaths[CompositionSlotIds.ReplaceBase];
            byte[] baseImage = File.ReadAllBytes(basePath);

            // The NT51929 family cascade takes any chip count from 2 to 8, so its DiffDLM file grows with it.
            if (!singleChip && !headerAtA000)
            {
                chipCount = baseImage[0x702B];
                steps = Model.Fw200Cascade(chipCount, vn: true);
                files[Model.Diff] = SyntheticPayload.Create((chipCount - 1) * 0x1400, caseId + "/" + Model.Diff);
            }

            byte[] expected = ExpectedBanks(baseImage, files, steps, headerAtA000);
            using var outputs = TempWorkspace.Create("nfc-ctrlram-ab-output");
            byte[] actual = await Synthetic.BuildAsync(outputs, icId, runtimeCase.SelectionToken!, basePath, files);

            Synthetic.AssertSameImage(expected, actual);
        }
    }

    private static byte[] ExpectedBanks(
        byte[] baseImage, Dictionary<string, byte[]> files, Model.Step[] steps, bool headerAtA000)
    {
        int bank = baseImage.Length / 2;
        int[] addressFields = headerAtA000 ? [0xA100, 0xA110, 0xA120] : [0x7164, 0x7168, 0x716C];
        byte[] expected = [.. baseImage];
        foreach (int bankStart in new[] { 0, bank })
        {
            byte[] local = baseImage.AsSpan(bankStart, bank).ToArray();
            MoveAddresses(local, addressFields, -bankStart);
            byte[] replaced = Model.Apply(local, files, steps);
            MoveAddresses(replaced, addressFields, bankStart);
            replaced.CopyTo(expected.AsSpan(bankStart));
        }

        if (headerAtA000)
        {
            Model.RecalculateMovedHeaderCrc(expected, bank);
        }

        return expected;
    }

    // The owner AB Merge image of NT51950 proves which bytes the moved B Header CRC covers.
    private static void AssertOwnerAbImageHoldsTheMovedHeaderCrc()
    {
        JsonElement owner = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.AbMerge, "nt51950-ab-boe-d82t80");
        byte[] image = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(
            CanonicalGoldenTestData.Artifact(owner, "expected-output")));
        int bank = image.Length / 2;
        GoldenAssert.AssertValueEqualsGolden(
            BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(bank + 0xA130, sizeof(uint))),
            Model.MovedHeaderCrc(image, bank));
    }

    private static void MoveAddresses(byte[] image, int[] fields, int delta)
    {
        foreach (int field in fields)
        {
            uint address = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(field, sizeof(uint)));
            BinaryPrimitives.WriteUInt32LittleEndian(
                image.AsSpan(field, sizeof(uint)), checked((uint)(address + delta)));
        }
    }
}
