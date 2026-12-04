// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    // The member is a publication axis, never a filename or captured-byte guess.
    // General's existing Domain contract is the expanded literal filename.
    private static IcFileResult<CompiledOutputNamingRequirement> ProjectGeneralNaming(
        IcRuleSelection selection, string memberId)
    {
        IcNaming naming = selection.Naming;
        if (!selection.Binding.IcRefs.Contains(memberId, StringComparer.Ordinal) ||
            naming.RuleId is not null || naming.ArtifactType is not (null or "unspecified") ||
            naming.InvalidCharacters is not (null or "reject") ||
            naming.Tokens is not [IcNamingToken token] || token.Fact != "compiled-ic" ||
            token.Formatter != "lowercase" || token.MissingText is not null)
        {
            return NamingFailure(naming.Mark, IcFileErrorCode.UnsupportedPlan,
                "OutputNamingRequirement.General", "General requires its exact compiled-member literal declaration");
        }
        CompiledOutputNamingRequirement.ValidateCanonicalIcIdentity(memberId, nameof(memberId));
        string template = naming.Template.Replace("{" + token.Id + "}", memberId.ToLowerInvariant(), StringComparison.Ordinal);
        return new IcFileResult<CompiledOutputNamingRequirement>.Success(new CompiledOutputNamingRequirement(
            template, !naming.Locked, CompiledOutputInvalidCharacterPolicy.Reject, []));
    }
}
