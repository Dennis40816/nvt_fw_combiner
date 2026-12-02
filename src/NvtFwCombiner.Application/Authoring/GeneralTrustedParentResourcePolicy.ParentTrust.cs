namespace NvtFwCombiner.Application.Authoring;

/// <summary>Exact trusted resource authority with validated publication compatibility.</summary>
public sealed partial record GeneralTrustedParentResourcePolicy
{
    internal SavedRuleParentTrust? ParentTrust { get; private init; }

    /// <summary>Attaches validated publication compatibility for this same exact current parent.</summary>
    public GeneralTrustedParentResourcePolicy WithParentTrust(SavedRuleParentTrust parentTrust)
    {
        ArgumentNullException.ThrowIfNull(parentTrust);
        return ParentIdentity == parentTrust.Current
            ? this with { ParentTrust = parentTrust }
            : throw new SavedRuleParentRegistrationException();
    }
}
