// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.Capabilities;

public sealed partial record CanonicalCapabilityCompilationContract
{
    /// <summary>Replaces semantic bindings while retaining all other admission facts, including bank tuples.</summary>
    internal CanonicalCapabilityCompilationContract WithSemanticBindings(IEnumerable<string> bindings)
    {
        return new CanonicalCapabilityCompilationContract(ProfileId, ProfileVersion, TrustedDefinitionSha256,
            AllowedMapVariantIds, CompilerSemanticId, bindings, AllowsLogicalOutput, DeclaredLogicalFamilyId,
            _unofferedSelectionGroupMemberSlotIds)
        {
            IcSourceTree = IcSourceTree,
            BankDefinitions = BankDefinitions,
        };
    }
}
