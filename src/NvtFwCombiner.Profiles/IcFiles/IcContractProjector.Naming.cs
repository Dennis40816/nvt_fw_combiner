// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal const string LocalDatePinReason = "owner decision, production still uses the UTC date";
    internal const string LocalDatePinPath = "OutputNamingRequirement.TokenRequirements[date].SourceKind";

    internal static IcFileResult<CompiledOutputNamingRequirement> ProjectNaming(
        IcRuleSelection selection, IcCompiledRulePlan compiled)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(compiled);
        if (compiled.Naming != selection.Naming)
        {
            return NamingFailure(selection.Naming.Mark, IcFileErrorCode.InvalidCompilation,
                "OutputNamingRequirement", "compiled naming differs from selection");
        }
        return ProjectNaming(selection);
    }

    internal static IcFileResult<CompiledOutputNamingRequirement> ProjectNaming(IcRuleSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return Capture(selection, () => ProjectDeclaredNaming(selection));
    }

    private static IcFileResult<CompiledOutputNamingRequirement> ProjectDeclaredNaming(IcRuleSelection selection)
    {
        IcNaming naming = selection.Naming;
        IcNamingAdmission.Validate(naming);
        IcNamingAdmission.CheckMetadata(naming, selection.Layout);
        IcNamingToken? localDate = naming.Tokens.FirstOrDefault(static token => IcNamingAdmission.Source(token) == "run-date-local");
        if (localDate is not null)
        {
            // There is deliberately no local -> UTC lowering. The comparison
            // inventory retains this one exact difference and compares every
            // other declared fact independently of this refusal.
            return NamingFailure(localDate.Mark, IcFileErrorCode.MissingFact, LocalDatePinPath, LocalDatePinReason);
        }

        CompiledOutputInvalidCharacterPolicy invalidCharacters = naming.InvalidCharacters switch
        {
            null when naming.Tokens.IsEmpty => CompiledOutputInvalidCharacterPolicy.Reject,
            "reject" => CompiledOutputInvalidCharacterPolicy.Reject,
            "replace-underscore" => CompiledOutputInvalidCharacterPolicy.ReplaceUnderscore,
            _ => throw NamingError(naming.Mark, "OutputNamingRequirement.InvalidCharacterPolicy"),
        };
        CompiledOutputArtifactType artifact = naming.ArtifactType switch
        {
            null when naming.Tokens.IsEmpty => CompiledOutputArtifactType.Unspecified,
            "unspecified" => CompiledOutputArtifactType.Unspecified,
            "flash-code" => CompiledOutputArtifactType.FlashCode,
            "tp-firmware" => CompiledOutputArtifactType.TpFirmware,
            _ => throw NamingError(naming.Mark, "OutputNamingRequirement.OutputArtifactType"),
        };
        CompiledOutputTokenRequirement[] tokens = [.. naming.Tokens.Select(token => ProjectToken(token, selection.Layout))];
        return ConstructNaming(naming, invalidCharacters, artifact, tokens);
    }

    private static IcFileResult<CompiledOutputNamingRequirement> ConstructNaming(IcNaming naming,
        CompiledOutputInvalidCharacterPolicy invalidCharacters, CompiledOutputArtifactType artifact,
        CompiledOutputTokenRequirement[] tokens)
    {
        CompiledOutputNamingRequirement requirement;
        try
        {
            requirement = new CompiledOutputNamingRequirement(naming.Template, !naming.Locked, invalidCharacters,
                naming.Tokens.Select(static token => token.Id), naming.RuleId, artifact,
                naming.RuleId is null ? null : tokens);
        }
        catch (ArgumentException error)
        {
            return NamingFailure(naming.Mark, IcFileErrorCode.InvalidCompilation, "OutputNamingRequirement", error.Message);
        }
        if (!tokens.Select(static token => token.TokenId).SequenceEqual(
            requirement.TokenRequirements.Select(static token => token.TokenId), StringComparer.Ordinal))
        {
            return NamingFailure(naming.Mark, IcFileErrorCode.InvalidCompilation, "OutputNamingRequirement.TokenOrder",
                "declared token order differs from the Domain canonical token order");
        }

        // Legacy contracts generate token requirements inside Domain. Verify
        // those complete values against declarations rather than discarding
        // a declared typed source or a changed bank placeholder.
        foreach ((CompiledOutputTokenRequirement declared, CompiledOutputTokenRequirement actual) in tokens.Zip(requirement.TokenRequirements))
        {
            if (declared != actual)
            {
                IcNamingToken token = naming.Tokens.First(token => token.Id == declared.TokenId);
                string field = declared.SourceKind != actual.SourceKind ? "SourceKind" :
                    declared.MetadataBindingId != actual.MetadataBindingId ? "MetadataBindingId" :
                    declared.MetadataSpaceId != actual.MetadataSpaceId ? "MetadataSpaceId" :
                    declared.MissingPolicy != actual.MissingPolicy ? "MissingPolicy" : "Placeholder";
                return NamingFailure(token.Mark, IcFileErrorCode.MissingFact,
                    $"OutputNamingRequirement.TokenRequirements[{token.Id}].{field}",
                    "legacy Domain token requirements do not match the explicit declaration");
            }
        }
        return new IcFileResult<CompiledOutputNamingRequirement>.Success(requirement);
    }

    private static CompiledOutputTokenRequirement ProjectToken(IcNamingToken token, IcLayout layout)
    {
        CompiledOutputTokenSourceKind source = IcNamingAdmission.Source(token) switch
        {
            "unspecified" => CompiledOutputTokenSourceKind.Unspecified,
            "compiled-ic" => CompiledOutputTokenSourceKind.CompiledIc,
            "run-date-utc" => CompiledOutputTokenSourceKind.RunDateUtc,
            "dpcmi-version" => CompiledOutputTokenSourceKind.DpcmiVersion,
            "firmware-config-tp-version" => CompiledOutputTokenSourceKind.FirmwareConfigTpVersion,
            _ => throw NamingError(token.Mark, "OutputNamingRequirement.TokenRequirements.SourceKind"),
        };
        try
        {
            return new CompiledOutputTokenRequirement(token.Id, source,
                IcNamingAdmission.ResolveBinding(token, layout),
                token.MissingText is null ? CompiledOutputTokenMissingPolicy.Block : CompiledOutputTokenMissingPolicy.UsePlaceholder,
                token.MissingText, token.MetadataSpace);
        }
        catch (ArgumentException error)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, token.Mark,
                "OutputNamingRequirement.TokenRequirements", error.Message));
        }
    }

    private static IcBindingException NamingError(SourceMark mark, string subject)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, subject));
    }

    private static IcFileResult<CompiledOutputNamingRequirement>.Failure NamingFailure(
        SourceMark mark, IcFileErrorCode code, string subject, string reason)
    {
        return new IcFileResult<CompiledOutputNamingRequirement>.Failure(new IcFileError(code, mark, subject, reason));
    }
}
