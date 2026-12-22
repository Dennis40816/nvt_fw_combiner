namespace NvtFwCombiner.Profiles.Composition;

internal sealed record V2RuntimeReferenceBankReplaceRequest(
    string BankInstanceId,
    V2RuntimeReferenceReplaceCompileRequest Replace);
