// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2BankReferenceStages
{
    private const string PartialBankSeedReason = "Clone only this bank's immutable local Reference slice.";
    private const string PartialBankPublishReason = "Publish only the selected local slice; retain the rest of each AB bank.";
}
