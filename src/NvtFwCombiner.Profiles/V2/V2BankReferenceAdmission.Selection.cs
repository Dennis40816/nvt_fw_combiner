// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2BankReferenceAdmission
{
    internal static void ValidateSelectedBankCount(int count)
    {
        RequireBankShape(count is >= 1 and <= 2, "One or two selected banks are required.");
    }

    internal static void ValidateSelectedBank(string bankInstanceId, HashSet<string> seen)
    {
        RequireBankShape(bankInstanceId is "a-bank" or "b-bank" && seen.Add(bankInstanceId),
            "Selected banks must be unique canonical A/B instances.");
    }

    internal static int RequirePartialBankNativeCount(ulong? count)
    {
        return count is >= 1 and <= 2 ? checked((int)count.Value) :
            throw new ArgumentException(
                $"AB native IC count Read {(count is null ? "unavailable" : count.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))}; expected 1 or 2.");
    }
}
