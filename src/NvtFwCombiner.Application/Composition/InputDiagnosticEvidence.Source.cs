// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial record InputDiagnosticEvidence
{
    /// <summary>Translates bank-local source evidence into its captured complete-file coordinates; bank-local allowed lengths are dropped.</summary>
    public InputDiagnosticEvidence TranslateSource(string addressSpaceId, long bankStart, long referenceLength)
    {
        return new(addressSpaceId,
            ActualLength.HasValue ? referenceLength : null,
            RequiredEndExclusive is { } end ? checked(bankStart + end) : null,
            TranslateSourceRange(SourceRange, bankStart),
            RepeatedByte);
    }

    internal static ByteRange? TranslateSourceRange(ByteRange? range, long bankStart)
    {
        return range is { } source ? new ByteRange(checked(bankStart + source.Start), source.Length) : null;
    }
}
