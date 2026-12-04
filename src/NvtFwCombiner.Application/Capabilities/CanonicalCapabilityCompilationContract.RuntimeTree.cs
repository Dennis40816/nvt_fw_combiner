// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

public sealed partial record CanonicalCapabilityCompilationContract
{
    private const string RuntimeSourceTreeBindingPrefix = "runtime-source-tree:";

    /// <summary>Names the exact source tree in the compilation contract's semantic bindings.</summary>
    public static string RuntimeSourceTreeBinding(IcTreeSourceIdentity tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return RuntimeSourceTreeBindingPrefix + tree.TreeDigest;
    }

    /// <summary>Retains all contract facts while binding runtime compilation to one source tree.</summary>
    public CanonicalCapabilityCompilationContract WithRuntimeSourceTree(IcTreeSourceIdentity tree)
    {
        return new CanonicalCapabilityCompilationContract(ProfileId, ProfileVersion, TrustedDefinitionSha256,
            AllowedMapVariantIds, CompilerSemanticId, [.. SemanticBindingIds, RuntimeSourceTreeBinding(tree)],
            AllowsLogicalOutput, DeclaredLogicalFamilyId, _unofferedSelectionGroupMemberSlotIds)
        {
            IcSourceTree = tree,
            BankDefinitions = BankDefinitions,
        };
    }
}
