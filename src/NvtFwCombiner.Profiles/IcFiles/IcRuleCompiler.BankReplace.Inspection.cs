// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    // Detection and execution share the same declared geometry and native-input admission.
    // Detection never compiles or invokes a processor.
    internal static IcFileResult<int> InspectBankReplaceReference(IcRuleCatalog catalog,
        IcRuleSelection selection, FirmwareArtifactPayload reference, out bool hasTrustedShape)
    {
        hasTrustedShape = false;
        try
        {
            if (!selection.Facts.TryGetValue("ic-count", out IcFactValue? count))
            {
                throw BankError(selection, IcFileErrorCode.MissingFact, "ic-count");
            }
            int expected = checked((int)IcRuleSelector.ParseInteger(count));
            AdmitBankReplaceSteps(selection);
            if (selection.Layout.BankProcessing.All(static bank => bank.AddressRebases.All(static rebase => rebase.Restore)))
            {
                V2BankReferenceAdmission.ValidateAbNativeCountViews(selection.Layout.Banks.Length,
                    reference.LengthBytes, selection.Layout.Size.Length!.Value);
            }
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, reference);
            AdmitBankViews(selection, views);
            IcRuleSelection local = SelectBankLocal(catalog, selection, "a-bank",
                IcNumberSelectionTokens.NumberSelectorTopology(expected));
            ValidateBankReplaceReference(selection, local, reference, expected, views, out hasTrustedShape);
            return new IcFileResult<int>.Success(expected);
        }
        catch (IcBindingException exception)
        {
            return new IcFileResult<int>.Failure(exception.Error);
        }
        catch (ArgumentException exception)
        {
            return new IcFileResult<int>.Failure(new(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, exception.Message));
        }
        catch (OverflowException)
        {
            return new IcFileResult<int>.Failure(new(IcFileErrorCode.RangeOverflow, selection.Plan.Mark, selection.Plan.Id));
        }
    }
}
