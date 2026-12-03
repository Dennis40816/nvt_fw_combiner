// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Application.Capabilities;

public sealed partial record CanonicalCapabilityCompilationContract
{
    private const string BankVariantBindingPrefix = "bank-variant:";

    private ImmutableDictionary<string, ImmutableArray<string>> BankDefinitions { get; init; } =
        ImmutableDictionary<string, ImmutableArray<string>>.Empty;

    /// <summary>Retains each declared composite definition with its exact postbuild bindings in the capability pin.</summary>
    public CanonicalCapabilityCompilationContract WithBankDefinitions(
        ImmutableDictionary<string, ImmutableArray<string>> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        return new CanonicalCapabilityCompilationContract(ProfileId, ProfileVersion, TrustedDefinitionSha256,
            AllowedMapVariantIds, CompilerSemanticId,
            [.. SemanticBindingIds.Where(static binding => !binding.StartsWith(BankVariantBindingPrefix, StringComparison.Ordinal)),
             .. definitions.SelectMany(static pair => pair.Value.Select(binding => BankVariantBindingPrefix + pair.Key + ":" + binding))],
            AllowsLogicalOutput, DeclaredLogicalFamilyId, _unofferedSelectionGroupMemberSlotIds)
        {
            IcSourceTree = IcSourceTree,
            BankDefinitions = definitions,
        };
    }

    private bool AdmitsBankDefinition(string hash)
    {
        return BankDefinitions.IsEmpty ? TrustedDefinitionSha256 == hash : BankDefinitions.ContainsKey(hash);
    }

    private string[]? BankSemanticBindings(string hash)
    {
        // A variant selects its entire definition/postbuild tuple, never independent union members.
        return BankDefinitions.IsEmpty ? null :
            [.. _semanticBindingIds.Where(static binding => !binding.StartsWith(BankVariantBindingPrefix, StringComparison.Ordinal))
                .Except(BankDefinitions.Values.SelectMany(static bindings => bindings), StringComparer.Ordinal)
                .Concat(BankDefinitions[hash]).Order(StringComparer.Ordinal)];
    }
}
