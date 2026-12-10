// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Uses the existing bank-reference assembler for public-host source-switch tests.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>All five AB families must retain complete output, inactive banks and exact write authority.</summary>
        [Theory]
        [InlineData("NT51919", "single", "nt51929-fw200-single-auto-prj-594-20260717", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51929", "single", "nt51929-fw200-single-auto-prj-594-20260717", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51932", "cascade_2to8", "nt51932-fw200-cascade3-auto-prj-525-20260718", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", AbCtrlRamBankSelection.A)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", AbCtrlRamBankSelection.B)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.A)]
        [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.B)]
        [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", AbCtrlRamBankSelection.A)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", AbCtrlRamBankSelection.B)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.A)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.B)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.Both)]
        public async Task AbCtrlRamPublicHostBuildsMatchV2(string ic, string number, string caseId, AbCtrlRamBankSelection banks)
        {
            using TempWorkspace workspace = TempWorkspace.Create("ab-ctrlram-source-host");
            Dictionary<string, byte[]> inputs = Comparison.AbCtrlRamHostInputs(ic, number, caseId);

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, new AbCtrlRamDraftState(banks), workspace);
        }

        /// <summary>Perfect-family A-only and B-only selections retain the V2 plan, complete output and write ranges.</summary>
        [Theory]
        [InlineData("NT51919", AbCtrlRamBankSelection.A)]
        [InlineData("NT51919", AbCtrlRamBankSelection.B)]
        [InlineData("NT51929", AbCtrlRamBankSelection.A)]
        [InlineData("NT51929", AbCtrlRamBankSelection.B)]
        [InlineData("NT51932", AbCtrlRamBankSelection.A)]
        [InlineData("NT51932", AbCtrlRamBankSelection.B)]
        public async Task AbCtrlRamPublicHostSelectedBankMatchesV2(string ic, AbCtrlRamBankSelection banks)
        {
            using TempWorkspace workspace = TempWorkspace.Create("ab-ctrlram-selected-bank");
            Dictionary<string, byte[]> inputs = Comparison.AbCtrlRamHostInputs(ic, "single", "nt51929-fw200-single-auto-prj-594-20260717");
            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, "single", inputs, new AbCtrlRamDraftState(banks), workspace);
        }
    }

    private Dictionary<string, byte[]> AbCtrlRamHostInputs(string ic, string number, string caseId)
    {
        V2BuiltInFirmwareSource source = new();
        CapabilityRouteIdentity identity = source.ResolveAbReferenceRoute(ic, number).Require();
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId)
            ?? throw new InvalidDataException("The comparison fixture requires an exact bank declaration.");
        Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, checked((int)binding.Local.Map.CapacityBytes));
        inputs[CompositionSlotIds.ReplaceBase] = AssembleBankComparisonReference(binding, inputs[CompositionSlotIds.ReplaceBase]);
        return inputs;
    }
}
