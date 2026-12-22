// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Retains catalog-owned definition pin authority for dynamic consumers.</summary>
public sealed partial record CanonicalDynamicRoute
{
    /// <summary>Verifies the policy pin through the catalog owner before issuing definition authority.</summary>
    public VerifiedDefinition VerifyDefinitionPin(CanonicalCapabilityPolicyRoute policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return new VerifiedDefinition(CanonicalCapabilityCatalogSource.MaterializeDynamic(policy, _ => this));
    }

    /// <summary>A complete definition admitted by the canonical policy pin owner.</summary>
    public sealed class VerifiedDefinition
    {
        internal VerifiedDefinition(CanonicalDynamicCapabilityDefinition definition)
        {
            Definition = definition;
        }

        /// <summary>The immutable definition whose policy pin was verified.</summary>
        public CanonicalDynamicCapabilityDefinition Definition { get; }
    }
}
