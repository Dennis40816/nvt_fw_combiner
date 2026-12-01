// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// A test-only, full declaration comparison. It never renders a name or lowers
// calendar values. Comparing every leaf prevents a token from masking another
// token's source, binding, order, policy, placeholder or formatting mutation.
internal static class IcNamingContractComparison
{
    internal static PlanDifference[] Compare(CompiledOutputNamingRequirement expected, IcRuleSelection selection,
        IcProjectionIdentityMap? identities = null)
    {
        Dictionary<string, string?> left = ProductFacts(expected);
        Dictionary<string, string?> right = DeclarationFacts(selection, identities ?? new IcProjectionIdentityMap(selection.Ic.IdentityAliases));
        return CompareFacts(left, right);
    }

    private static PlanDifference[] CompareFacts(Dictionary<string, string?> expected, Dictionary<string, string?> actual)
    {
        List<PlanDifference> differences = [];
        foreach (string path in expected.Keys.Union(actual.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            string? left = expected.TryGetValue(path, out string? value) ? value : "<undeclared>";
            string? right = actual.TryGetValue(path, out value) ? value : "<undeclared>";
            if (!StringComparer.Ordinal.Equals(left, right))
            {
                differences.Add(new PlanDifference(path, left, right));
            }
        }
        return [.. differences];
    }

    internal static Dictionary<string, string?> ProductFacts(CompiledOutputNamingRequirement output)
    {
        Dictionary<string, string?> facts = Header(output.FileNameTemplate, output.AllowOverride,
            InvalidCharacters(output.InvalidCharacterPolicy), output.RuleId, Artifact(output.OutputArtifactType),
            output.TokenRequirements.Select(static token => token.TokenId));
        foreach (CompiledOutputTokenRequirement token in output.TokenRequirements)
        {
            string source = Source(token.SourceKind);
            string? fact = token.SourceKind switch
            {
                CompiledOutputTokenSourceKind.Unspecified => token.TokenId switch
                {
                    "date" => "run-date-local",
                    "ic" => "compiled-ic",
                    _ => "unspecified",
                },
                CompiledOutputTokenSourceKind.CompiledIc or CompiledOutputTokenSourceKind.RunDateUtc => source,
                CompiledOutputTokenSourceKind.DpcmiVersion or CompiledOutputTokenSourceKind.FirmwareConfigTpVersion => null,
                _ => throw new InvalidOperationException("Unknown product token source."),
            };
            string? formatter = token.SourceKind == CompiledOutputTokenSourceKind.Unspecified ? null : token.TokenId switch
            {
                "date" => "yyyyMMdd",
                _ => source,
            };
            string? fromFields = token.SourceKind switch
            {
                CompiledOutputTokenSourceKind.DpcmiVersion => "fields.version-info.dp",
                CompiledOutputTokenSourceKind.FirmwareConfigTpVersion => "fields.version-info.tp",
                CompiledOutputTokenSourceKind.Unspecified or CompiledOutputTokenSourceKind.CompiledIc or
                    CompiledOutputTokenSourceKind.RunDateUtc => null,
                _ => throw new InvalidOperationException("Unknown product token source."),
            };
            string? declaredSource = token.SourceKind == CompiledOutputTokenSourceKind.Unspecified &&
                (token.TokenId is "date" or "ic") ? "unspecified" : null;
            AddToken(facts, token.TokenId, source, token.MetadataBindingId, token.MetadataSpaceId,
                token.MissingPolicy.ToString(), token.Placeholder, fact, fromFields, formatter, declaredSource);
        }
        return facts;
    }

    internal static Dictionary<string, string?> DeclarationFacts(IcRuleSelection selection, IcProjectionIdentityMap identities)
    {
        IcNaming naming = selection.Naming;
        Dictionary<string, string?> facts = Header(naming.Template, !naming.Locked,
            naming.InvalidCharacters ?? "reject", naming.RuleId, naming.ArtifactType ?? "unspecified",
            naming.Tokens.Select(static token => token.Id));
        foreach (IcNamingToken token in naming.Tokens)
        {
            string source = IcNamingAdmission.Source(token);
            string? binding = IcNamingAdmission.ResolveBinding(token, selection.Layout);
            AddToken(facts, token.Id, source == "run-date-utc" ? "run-date-local" : source,
                binding is null ? null : identities.Identity(binding), token.MetadataSpace,
                token.MissingText is null ? "Block" : "UsePlaceholder", token.MissingText,
                token.Fact == "run-date-utc" ? "run-date-local" : token.Fact, token.FromFields, token.Formatter, token.SourceKind);
        }
        return facts;
    }

    private static Dictionary<string, string?> Header(string template, bool allowOverride,
        string invalidCharacters, string? rule, string artifact, IEnumerable<string> tokenIds)
    {
        string[] ids = [.. tokenIds];
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["OutputNamingRequirement.FileNameTemplate"] = template,
            ["OutputNamingRequirement.AllowOverride"] = allowOverride.ToString(CultureInfo.InvariantCulture),
            ["OutputNamingRequirement.InvalidCharacterPolicy"] = invalidCharacters,
            ["OutputNamingRequirement.RuleId"] = rule,
            ["OutputNamingRequirement.OutputArtifactType"] = artifact,
            ["OutputNamingRequirement.TokenOrder"] = string.Join(",", ids),
            ["OutputNamingRequirement.TokenRequirements.Count"] = ids.Length.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static void AddToken(Dictionary<string, string?> facts, string id, string source,
        string? binding, string? space, string missing, string? placeholder,
        string? fact, string? fromFields, string? formatter, string? declaredSource)
    {
        string root = "OutputNamingRequirement.TokenRequirements[" + id + "].";
        facts.Add(root + "TokenId", id);
        facts.Add(root + "SourceKind", source);
        facts.Add(root + "MetadataBindingId", binding);
        facts.Add(root + "MetadataSpaceId", space);
        facts.Add(root + "MissingPolicy", missing);
        facts.Add(root + "Placeholder", placeholder);
        facts.Add(root + "Fact", fact);
        facts.Add(root + "FromFields", fromFields);
        facts.Add(root + "Formatter", formatter);
        facts.Add(root + "DeclaredSourceKind", declaredSource);
    }

    private static string Source(CompiledOutputTokenSourceKind source)
    {
        return source switch
        {
            CompiledOutputTokenSourceKind.Unspecified => "unspecified",
            CompiledOutputTokenSourceKind.CompiledIc => "compiled-ic",
            CompiledOutputTokenSourceKind.RunDateUtc => "run-date-local",
            CompiledOutputTokenSourceKind.DpcmiVersion => "dpcmi-version",
            CompiledOutputTokenSourceKind.FirmwareConfigTpVersion => "firmware-config-tp-version",
            _ => throw new InvalidOperationException("Unknown product token source."),
        };
    }

    private static string Artifact(CompiledOutputArtifactType artifact)
    {
        return artifact switch
        {
            CompiledOutputArtifactType.Unspecified => "unspecified",
            CompiledOutputArtifactType.FlashCode => "flash-code",
            CompiledOutputArtifactType.TpFirmware => "tp-firmware",
            _ => throw new InvalidOperationException("Unknown product artifact."),
        };
    }

    private static string InvalidCharacters(CompiledOutputInvalidCharacterPolicy policy)
    {
        return policy switch
        {
            CompiledOutputInvalidCharacterPolicy.Reject => "reject",
            CompiledOutputInvalidCharacterPolicy.ReplaceUnderscore => "replace-underscore",
            _ => throw new InvalidOperationException("Unknown product invalid-character policy."),
        };
    }
}

/// <summary>Compares every naming fact and the complete lowered Domain requirement.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static void CompareNamingProjection(CompiledOutputNamingRequirement expected, IcRuleSelection selection,
        IcFileResult<CompiledOutputNamingRequirement> projected, List<PlanDifference> differences, IcProjectionIdentityMap identities)
    {
        differences.AddRange(IcNamingContractComparison.Compare(expected, selection, identities));
        // Successful projections also compare all public Domain properties,
        // including its exclusively selected RendererKind.
        CompareProjected("OutputNamingRequirement", expected, projected, differences);
    }
}
