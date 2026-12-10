// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares synthetic extended references after the real local and AB processors run.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets longer declared flash sizes and a nonstandard length for each Partial-family Standard route.</summary>
    public static TheoryData<string, string, string, int, int, bool> EdgeStandardLongReferenceCases()
    {
        TheoryData<string, string, string, int, int, bool> rows = [];
        (string Ic, string Number, string CaseId, int TemplateLength)[] templates =
        [
            ("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x40000),
            ("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x40000),
            ("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x80000),
            ("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x80000),
        ];
        foreach ((string ic, string number, string caseId, int templateLength) in templates)
        {
            V2RuntimeReferenceReplaceSourceEnvelope envelope = ProductReferenceEnvelope(ic, templateLength);
            long[] lengths = [.. envelope.ExpectedOuterLengths.Where(length => length > templateLength), templateLength + 0x101];
            foreach (long length in lengths)
            {
                rows.Add(ic, number, caseId, templateLength, checked((int)length), false);
                rows.Add(ic, number, caseId, templateLength, checked((int)length), true);
            }
        }
        Assert.Equal(20, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Long Standard references retain complete output and tails or the exact V2 version-edit refusal.</summary>
        [Theory]
        [MemberData(nameof(EdgeStandardLongReferenceCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task EdgeStandardLongReferenceHostsMatchV2(string ic, string number, string caseId,
            int templateLength, int length, bool editVersion)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("edge-standard-reference-tail");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, templateLength);
            CtrlRamFirmwareVersionDraftState? draft = editVersion ? new(0x27, 0x04) : null;

            await Comparison.AssertEdgeReferenceTailAsync(ic, number, inputs, length, draft, workspace);
        }
    }

    /// <summary>Gets all bank/edit combinations on the four Partial definitions with longer reference envelopes.</summary>
    public static TheoryData<string, int, int, AbCtrlRamBankSelection, bool, bool> EdgePartialAbLongReferenceCases()
    {
        TheoryData<string, int, int, AbCtrlRamBankSelection, bool, bool> rows = [];
        (string Ic, int Count, int Length)[] references =
        [
            ("NT51950", 1, 0x100000),
            ("NT51950", 1, 0x80101),
            ("NT51950", 2, 0x100101),
            ("NT51951", 1, 0x100101),
            ("NT51951", 2, 0x100101),
        ];
        (AbCtrlRamBankSelection Banks, bool EditA, bool EditB)[] selections =
        [
            (AbCtrlRamBankSelection.A, false, false),
            (AbCtrlRamBankSelection.B, false, false),
            (AbCtrlRamBankSelection.Both, false, false),
            (AbCtrlRamBankSelection.A, true, false),
            (AbCtrlRamBankSelection.B, false, true),
            (AbCtrlRamBankSelection.Both, true, false),
            (AbCtrlRamBankSelection.Both, false, true),
            (AbCtrlRamBankSelection.Both, true, true),
        ];
        foreach ((string ic, int count, int length) in references)
        {
            foreach ((AbCtrlRamBankSelection banks, bool editA, bool editB) in selections)
            {
                rows.Add(ic, count, length, banks, editA, editB);
            }
        }
        Assert.Equal(40, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Partial AB references retain complete V2 output or its exact known version-edit refusal.</summary>
        [Theory]
        [MemberData(nameof(EdgePartialAbLongReferenceCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task EdgePartialAbLongReferenceHostsMatchV2(string ic, int count, int length,
            AbCtrlRamBankSelection banks, bool editA, bool editB)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("edge-partial-ab-reference-tail");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(ic, count, workspace);
            AbCtrlRamDraftState draft = new(banks, editA ? new(0x27, 0x04) : null, editB ? new(0x27, 0x04) : null);

            await Comparison.AssertEdgeReferenceTailAsync(ic, SyntheticAbIcNumber(ic, count), inputs, length, draft, workspace);
        }
    }

    private async Task AssertEdgeReferenceTailAsync(string ic, string number, Dictionary<string, byte[]> inputs,
        int length, CtrlRamAuthoringDraftState? draft, TempWorkspace workspace)
    {
        byte[] seed = inputs[CompositionSlotIds.ReplaceBase];
        byte[] reference = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(length, 0xA5);
        seed.CopyTo(reference, 0);
        inputs[CompositionSlotIds.ReplaceBase] = reference;
        output.WriteLine($"synthetic, not Golden: {ic}/{number}; reference-base/output-image tail [{seed.Length}, {length}); draft={draft}");

        if (number == "cascade" && draft is CtrlRamFirmwareVersionDraftState or
            AbCtrlRamDraftState { AVersion: not null } or AbCtrlRamDraftState { BVersion: not null })
        {
            await AssertPostbuildPreparationRefusalAsync(ic, number, inputs, draft, workspace);
            return;
        }

        await AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, draft, workspace);

        string[] deliveredOutputs = ["v2/result.bin", "ic/result.bin"];
        Assert.All(deliveredOutputs, path =>
        {
            byte[] actual = IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor(path));
            Assert.Equal(reference.Length, actual.Length);
            Assert.Equal(reference.AsSpan(seed.Length).ToArray(), actual.AsSpan(seed.Length).ToArray());
        });
    }
}
