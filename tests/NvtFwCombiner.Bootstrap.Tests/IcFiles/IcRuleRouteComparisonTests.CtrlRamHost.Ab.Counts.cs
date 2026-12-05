// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares synthetic AB CtrlRAM references against V2; these rows are not Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Covers every declared chip count and A, B and Both for the five AB families.</summary>
    public static TheoryData<string, int, AbCtrlRamBankSelection> SyntheticAbCtrlRamHostCounts()
    {
        TheoryData<string, int, AbCtrlRamBankSelection> cases = [];
        string[] ics = ["NT51919", "NT51929", "NT51932", "NT51950", "NT51951"];
        AbCtrlRamBankSelection[] selections = [AbCtrlRamBankSelection.A, AbCtrlRamBankSelection.B, AbCtrlRamBankSelection.Both];
        foreach (string ic in ics)
        {
            int maximum = ic is "NT51950" or "NT51951" ? 2 : 8;
            for (int count = 1; count <= maximum; count++)
            {
                foreach (AbCtrlRamBankSelection banks in selections)
                {
                    cases.Add(ic, count, banks);
                }
            }
        }
        Assert.Equal(84, cases.Count);
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Synthetic, not Golden: preview and build retain V2 bytes, plans, reports and every unselected bank byte.</summary>
        [Theory]
        [MemberData(nameof(SyntheticAbCtrlRamHostCounts), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task SyntheticAbCtrlRamCountPublicHostMatchesV2(string ic, int count, AbCtrlRamBankSelection banks)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("synthetic-ab-ctrlram-count");
            Comparison.CapturedOutput.WriteLine($"synthetic, not golden: {ic}/{count}/{banks}");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(ic, count, workspace);

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, SyntheticAbIcNumber(ic, count), inputs,
                new AbCtrlRamDraftState(banks), workspace);
        }
    }

    // The AB routes take selector tokens. The reference firmware carries the exact chip count.
    private static string SyntheticAbIcNumber(string ic, int count)
    {
        return count == 1
            ? IcNumberSelectionTokens.SingleChip
            : ic is "NT51950" or "NT51951" ? IcNumberSelectionTokens.Cascade : IcNumberSelectionTokens.CascadeTwoToEight;
    }

    private async Task<Dictionary<string, byte[]>> SyntheticAbCtrlRamHostInputsAsync(string ic, int count, TempWorkspace workspace)
    {
        string number = SyntheticAbIcNumber(ic, count);
        V2BuiltInFirmwareSource source = new();
        CapabilityRouteIdentity identity = source.ResolveAbReferenceRoute(ic, number).Require();
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId)
            ?? throw new InvalidDataException("The synthetic AB comparison requires an exact bank declaration.");
        bool perfect = ic is "NT51919" or "NT51929" or "NT51932";
        string caseId = count == 2
            ? "nt51951-fw200-cascade2-auto-prj-599-20260731"
            : ic == "NT51950"
                ? "nt51950-fw200-single-auto-prj-676-20260717"
                : ic == "NT51951"
                    ? "nt51951-fw200-single-auto-prj-695-20260718"
                    : "nt51929-fw200-single-auto-prj-594-20260717";
        Dictionary<string, byte[]> inputs = perfect && count > 1
            ? SyntheticPerfectCascadeInputs(ic, count)
            : CtrlRamHostInputs(caseId, checked((int)binding.Local.Map.CapacityBytes));
        byte[] reference = perfect && count == 1
            ? CanonicalFormalRouteRuntimeFixtureCatalog.ReadCtrlRamCanonicalBase(identity, count).Bytes
            : inputs[CompositionSlotIds.ReplaceBase];
        inputs[CompositionSlotIds.ReplaceBase] = AssembleBankComparisonReference(binding,
            reference.AsSpan(0, checked((int)binding.Local.Map.CapacityBytes)).ToArray());

        // Normalize both banks after relocation, including the Partial-family B header, then freeze the V2 output.
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        ActiveSessionSnapshot session = PrepareCtrlRamHost(v2, ic, number, paths, inputs, new AbCtrlRamDraftState());
        CompositionRunResult normalized = await ExecuteCtrlRamHostAsync(v2, session, ic, number, paths, true,
            workspace.PathFor("seed/result.bin"));
        Assert.True(normalized.Succeeded, CompositionExecutionTestSupport.FormatIssues(normalized.Report.Issues));
        inputs[CompositionSlotIds.ReplaceBase] = normalized.OutputBytes.ToArray();
        // Replacement differs from the normalization input, so the selected bank must exercise actual writes.
        string[] replacementSlots = [.. inputs.Keys.Where(static slot => slot != CompositionSlotIds.ReplaceBase)];
        foreach (string slot in replacementSlots)
        {
            inputs[slot] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(inputs[slot].Length, 0xA5);
        }
        return inputs;
    }
}
