namespace NvtFwCombiner.Profiles;

internal static class ProfileCompilationIssueCodes
{
    internal const string SelectionStale = "profile.v2.selection.stale";
    internal const string RetiredExperience = "profile.v2.plan.retired-experience";
    internal const string VersionSourceEnvelopeNotAdmitted = "profile.v2.compile.version-source-envelope-not-admitted";
    internal const string SourceEnvelopeSourceMissing = "profile.v2.source-envelope.source-missing";
    internal const string SourceEnvelopeRootInvalid = "profile.v2.source-envelope.root-invalid";
    internal const string SourceEnvelopeNonTpOutputWrite = "profile.v2.source-envelope.non-tp-output-write";
}
