using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Domain.Composition.ExperienceIds;

namespace NvtFwCombiner.TestSupport;

/// <summary>One selection for both Build entries. Only the source-change case edits a workspace file.</summary>
public sealed record FixedEntryCase(
    string Workflow,
    string Ic,
    IReadOnlyList<(string Slot, string Path)> Inputs,
    string? Number = null,
    (int Source, int Target, int Length, int Size, byte Fill)? Mapping = null,
    Action? BeforeBuild = null,
    string? Error = null,
    string? Warning = null)
{
    private const string DpWarning = "DP_NONSTANDARD_SIZE_WARNING";
    private const string Standard50 = "51950-dp-256k";
    private const string Ab29 = "nt51929-ab-t05-d06";
    private const string Ctrl50 = "nt51950-fw200-single-auto-prj-676-20260717";

    /// <summary>Only IDs are enumerated at discovery. Materialize the inputs inside the test workspace.</summary>
    public static IReadOnlyDictionary<string, Func<TempWorkspace, FixedEntryCase>> Cases { get; } =
        new Dictionary<string, Func<TempWorkspace, FixedEntryCase>>(StringComparer.Ordinal)
        {
            ["SM-26"] = _ => Standard("NT51926", "nt51926-gen-flash"),
            ["SM-29"] = _ => Standard("NT51929", "nt51929-gen-flash"),
            ["SM-50"] = _ => Standard("NT51950", Standard50),
            ["SM-50-osd"] = w =>
            {
                // Extend only the envelope. The real DP leaves room for the selected TP.
                byte[] dp = File.ReadAllBytes(Artifact(StandardMerge, Standard50, "dp-input"));
                Array.Resize(ref dp, 0x60000);
                return Standard("NT51950", Standard50, w.Write("dp.bin", dp)) with { Warning = DpWarning };
            },
            ["SM-50-short"] = w => Standard("NT51950", Standard50, w.Write("dp.bin", new byte[0x36FFF])) with { Error = "profile.v2.plan.invalid-view" },

            ["AB-29"] = _ => Ab("NT51929", Ab29),
            ["AB-50"] = _ => Ab("NT51950", "nt51950-ab-boe-d82t80", "single"),
            ["AB-50-osd"] = _ => Ab("NT51950", "nt51950-ab-osd-d03t02-20260924", "single") with { Warning = DpWarning },
            ["AB-29-short"] = w => Ab("NT51929", Ab29, dp: w.Write("dp-short.bin", new byte[0x7FFFF])) with { Error = CompositionIssueCodes.InputAddressSpaceLengthMismatch },

            ["GM-offset"] = w => new(GeneralMerge, "NT51950",
                [("source", w.Write("source.bin", [0x10, 0x11, 0x12, 0x13, 0x14]))], Mapping: (1, 4, 3, 16, 0)),
            ["GM-fill"] = w => General(w, 0, 1),
            ["GM-source"] = w => General(w, 1, 0) with { Error = GeneralAuthoringIssueCodes.SourceOutOfBounds },
            ["GM-target"] = w => General(w, 0, 3) with { Error = GeneralAuthoringIssueCodes.TargetOutOfBounds },
            ["GM-changed"] = w => new(GeneralMerge, "NT51950", [("source", w.Write("source.bin", [0x10, 0x11, 0x12, 0x13]))],
                Mapping: (0, 8, 4, 16, 0xFF), BeforeBuild: () => w.Write("source.bin", [0x20, 0x21, 0x22, 0x23]),
                Warning: GeneralSelectedFileWarningCodes.Changed),

            ["CR-50-nf"] = _ => Ctrl50Nf("expected-output", "postbuild-nf-ctrlram"),
            ["CR-50-long"] = _ => Ctrl50Nf("tp-input", "postbuild-normal-ctrlram") with { Warning = CompositionIssueCodes.InputAddressSpaceTruncated },
            ["CR-26-vn"] = _ => new(CtrlRamReplace, "NT51926",
                [(CompositionSlotIds.ReplaceBase, Artifact(StandardMerge, "nt51926-gen-flash", "tp-input")),
                 ("replace-ctrlram-vn", Artifact(CtrlRamReplace, "nt51926-fw141-cascade2-auto-prj-597-20260717", "postbuild-vn-ctrlram"))],
                "cascade"),
            ["CR-51-short"] = w => new(CtrlRamReplace, "NT51951",
                [(CompositionSlotIds.ReplaceBase, Artifact(CtrlRamReplace, "nt51951-fw200-cascade2-auto-prj-599-20260731", "tp-firmware-input")),
                 ("replace-ctrlram-diff", w.Write("short-active-record.bin", [0xA5]))],
                "cascade", Error: CompositionIssueCodes.InputAddressSpaceLengthMismatch),
        };

    private static FixedEntryCase Standard(string ic, string id, string? dp = null)
    {
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(StandardMerge, id);
        return new(StandardMerge, ic,
            [(CompositionSlotIds.MergeDp, dp ?? PathFor(fixture, "dp-input")),
             (CompositionSlotIds.MergeTp, PathFor(fixture, "tp-input"))]);
    }

    private static FixedEntryCase Ab(string ic, string id, string? number = null, string? dp = null)
    {
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(AbMerge, id);
        return new(AbMerge, ic,
            [("dp-ab-input", dp ?? PathFor(fixture, "dp-ab-input")),
             ("tp-a-input", PathFor(fixture, "tp-a-input")),
             ("tp-b-input", PathFor(fixture, "tp-b-input"))], number);
    }

    private static FixedEntryCase General(TempWorkspace workspace, int source, int target)
    {
        return new(GeneralMerge, "NT51950", [("source", workspace.Write("source.bin", [0x10, 0x11]))],
            Mapping: (source, target, 2, 4, 0xFF));
    }

    private static FixedEntryCase Ctrl50Nf(string reference, string replacement)
    {
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(CtrlRamReplace, Ctrl50);
        return new(CtrlRamReplace, "NT51950",
            [(CompositionSlotIds.ReplaceBase, PathFor(fixture, reference)),
             ("replace-ctrlram-nf", PathFor(fixture, replacement))], "single");
    }

    private static string Artifact(string workflow, string id, string artifact)
    {
        return PathFor(CanonicalGoldenTestData.LoadDirectCase(workflow, id), artifact);
    }

    private static string PathFor(JsonElement fixture, string artifact)
    {
        return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, artifact));
    }
}
