// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the remaining retained workflows through complete public-host deliveries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {

    }

    private static string[] RemainingDeliveryArguments(TempWorkspace workspace, string workflow, string ic, string caseId)
    {
        switch (workflow)
        {
            case ExperienceIds.StandardMerge:
                JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(ic[2..], caseId);
                Dictionary<string, byte[]> standardInputs = V2StandardMergeGoldenTestSupport.ReadInputs(golden.GetProperty("inputs"));
                Dictionary<string, string> standardPaths = CompositionExecutionTestSupport.WriteInputFiles(workspace, standardInputs);
                return ["--profile", ic, "--dp", standardPaths[CompositionAddressSpaceIds.DpInput],
                    "--tp", standardPaths[CompositionAddressSpaceIds.TpInput]];
            case ExperienceIds.GeneralMerge:
                string first = workspace.Write("first/source.bin", [0x10, 0x11]);
                string second = workspace.Write("second/source.bin", [0x21, 0x22]);
                return ["--profile", ic, "--size", "0x8", "--mapping", $"0x0+0x1+0x2={first}",
                    "--mapping", $"0x0+0x5+0x2={second}"];
            case ExperienceIds.CtrlRamReplace:
                string ctrlRamCaseId = ic switch
                {
                    "NT51950" => "nt51950-fw200-single-auto-prj-676-20260717",
                    "NT51929" => "nt51929-fw200-single-auto-prj-594-20260717",
                    _ => throw new ArgumentOutOfRangeException(nameof(ic)),
                };
                Dictionary<string, byte[]> ctrlRamInputs = CtrlRamHostInputs(ctrlRamCaseId, 0x40000);
                Dictionary<string, string> ctrlRamPaths = CompositionExecutionTestSupport.WriteInputFiles(workspace, ctrlRamInputs);
                string[] replacements = [.. ctrlRamPaths.Where(static pair => pair.Key != CompositionSlotIds.ReplaceBase)
                    .SelectMany<KeyValuePair<string, string>, string>(static pair => ["--ctrlram", $"{pair.Key}={pair.Value}"])];
                return ["--profile", ic, "--ic-num", IcNumberSelectionTokens.SingleChip,
                    "--base", ctrlRamPaths[CompositionSlotIds.ReplaceBase], .. replacements];
            default:
                throw new ArgumentOutOfRangeException(nameof(workflow));
        }
    }

}
