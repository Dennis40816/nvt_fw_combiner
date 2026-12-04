// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    // Failure selection uses the existing native readers; the inspector still owns admission.
    internal static bool MatchesBankReferenceNativeCount(IcRuleCatalog catalog, IcRuleSelection selection, FirmwareArtifactPayload reference)
    {
        try
        {
            int expected = checked((int)IcRuleSelector.ParseInteger(selection.Facts["ic-count"]));
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, reference);
            if (selection.Layout.BankProcessing.All(static bank => bank.AddressRebases.All(static rebase => rebase.Restore)))
            {
                string? tpCodeRegion = selection.Layout.Banks.First(static bank => bank.Id == "a-bank").TpCodeRegion;
                if (tpCodeRegion is null || !selection.Layout.Regions.TryGetValue(tpCodeRegion, out IcRegion? tp))
                {
                    return false;
                }
                (byte a, byte b) = V2BankReferenceAdmission.ReadAbNativeCounts(reference, tp.Range.Start, views["b-bank"].Range.Start);
                return a == expected && b == expected;
            }
            IcRuleSelection local = SelectBankLocal(catalog, selection, "a-bank", IcNumberSelectionTokens.NumberSelectorTopology(expected));
            return ReadPartialBankCounts(selection, local, reference, views, expected).Values.All(count => count == expected);
        }
        catch (Exception exception) when (exception is IcBindingException or ArgumentException or OverflowException)
        {
            // An unreadable count cannot replace the original inspector refusal with another candidate's error.
            return false;
        }
    }

    private sealed partial class Compilation
    {
        private void AdmitRuntimeReferenceInputs()
        {
            IReadOnlyList<CompositionIssue> issues = IcContractProjector.ValidateRuntimeReferenceRequest(selection, new(
                request.Inputs.Select(static input => input is null ? null! : new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                request.Mappings));
            if (issues.Count != 0)
            {
                throw Error([.. issues]);
            }
        }

        private IcBindingException Error(List<CompositionIssue> issues)
        {
            IReadOnlyList<CompositionIssue> ordered = V2CompositionPlanCompileResult.Failed(issues).Issues;
            return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, ordered[0].Code)
            {
                CompilationIssues = [.. ordered],
            });
        }
    }
}
