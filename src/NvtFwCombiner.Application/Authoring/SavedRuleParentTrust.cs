namespace NvtFwCombiner.Application.Authoring;

/// <summary>One complete parent identity certified by an earlier product publication.</summary>
public sealed record SavedRulePublishedParent(
    string ProductVersion,
    SavedRuleParentIdentity Parent);

/// <summary>Rejects an invalid trusted registration before it can admit a rule.</summary>
internal sealed class SavedRuleParentRegistrationException : ArgumentException
{
    internal SavedRuleParentRegistrationException()
        : base("Earlier published parents must preserve the current profile, family and map identities and declare a publishing product version.")
    {
    }

    internal string Code { get; } = "saved-rule.parent-registration.invalid";
}

/// <summary>The sole matcher for current and explicitly certified earlier parent identities.</summary>
public sealed class SavedRuleParentTrust
{
    /// <summary>Snapshots and validates a registration's complete ordered publication list.</summary>
    public SavedRuleParentTrust(
        SavedRuleParentIdentity current,
        IEnumerable<SavedRulePublishedParent> earlierPublishedParents)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(earlierPublishedParents);
        SavedRulePublishedParent[] earlier = [.. earlierPublishedParents];
        if (earlier.Any(entry => entry is null ||
                string.IsNullOrWhiteSpace(entry.ProductVersion) ||
                entry.Parent is null || !HasSameFirmwareIdentity(current, entry.Parent)))
        {
            throw new SavedRuleParentRegistrationException();
        }

        Current = current;
        EarlierPublishedParents = Array.AsReadOnly(earlier);
    }

    /// <summary>The independently resolved current trusted parent.</summary>
    public SavedRuleParentIdentity Current { get; }

    /// <summary>Validated earlier publications in their declared order.</summary>
    public IReadOnlyList<SavedRulePublishedParent> EarlierPublishedParents { get; }

    /// <summary>Accepts only the exact current identity or an exact declared earlier identity.</summary>
    public bool Matches(SavedRuleParentIdentity candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return candidate == Current ||
            EarlierPublishedParents.Any(entry => entry.Parent == candidate);
    }

    private static bool HasSameFirmwareIdentity(
        SavedRuleParentIdentity current,
        SavedRuleParentIdentity earlier)
    {
        return StringComparer.Ordinal.Equals(current.ProfileId, earlier.ProfileId) &&
            StringComparer.Ordinal.Equals(current.ProfileVersion, earlier.ProfileVersion) &&
            StringComparer.Ordinal.Equals(current.ProfileContentHash, earlier.ProfileContentHash) &&
            StringComparer.Ordinal.Equals(current.FamilyId, earlier.FamilyId) &&
            StringComparer.Ordinal.Equals(current.FamilyVersion, earlier.FamilyVersion) &&
            StringComparer.Ordinal.Equals(current.FamilyContentHash, earlier.FamilyContentHash) &&
            StringComparer.Ordinal.Equals(current.MapId, earlier.MapId);
    }
}
