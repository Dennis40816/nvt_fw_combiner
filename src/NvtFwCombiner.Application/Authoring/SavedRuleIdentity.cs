using NvtFwCombiner.Domain;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Exact separately installed Trusted Parent referenced by one Saved Rule.</summary>
public sealed record SavedRuleParentIdentity
{
    /// <summary>Creates one exact bundle/profile/family/map identity.</summary>
    public SavedRuleParentIdentity(
        string bundleId,
        string bundleVersion,
        string bundleContentHash,
        string profileId,
        string profileVersion,
        string profileContentHash,
        string familyId,
        string familyVersion,
        string familyContentHash,
        string mapId)
    {
        BundleId = Require(bundleId, nameof(bundleId));
        BundleVersion = Require(bundleVersion, nameof(bundleVersion));
        BundleContentHash = RequireSha256(bundleContentHash, nameof(bundleContentHash));
        ProfileId = Require(profileId, nameof(profileId));
        ProfileVersion = Require(profileVersion, nameof(profileVersion));
        ProfileContentHash = RequireSha256(profileContentHash, nameof(profileContentHash));
        FamilyId = Require(familyId, nameof(familyId));
        FamilyVersion = Require(familyVersion, nameof(familyVersion));
        FamilyContentHash = RequireSha256(familyContentHash, nameof(familyContentHash));
        MapId = Require(mapId, nameof(mapId));
    }

    /// <summary>Exact bundle id.</summary>
    public string BundleId { get; }

    /// <summary>Exact bundle version.</summary>
    public string BundleVersion { get; }

    /// <summary>Exact bundle content hash.</summary>
    public string BundleContentHash { get; }

    /// <summary>Exact profile id.</summary>
    public string ProfileId { get; }

    /// <summary>Exact profile version.</summary>
    public string ProfileVersion { get; }

    /// <summary>Exact profile content hash.</summary>
    public string ProfileContentHash { get; }

    /// <summary>Exact firmware-family id.</summary>
    public string FamilyId { get; }

    /// <summary>Exact firmware-family version.</summary>
    public string FamilyVersion { get; }

    /// <summary>Exact firmware-family content hash.</summary>
    public string FamilyContentHash { get; }

    /// <summary>Canonical map id inside the exact family snapshot.</summary>
    public string MapId { get; }

    private static string Require(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value;
    }

    private static string RequireSha256(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return CanonicalSha256.IsValid(value)
            ? value
            : throw new ArgumentException(
                "Content hash must be 64 lowercase hexadecimal characters.",
                parameterName);
    }
}

/// <summary>Path-free canonical Saved Rule identity retained by compilation and reports.</summary>
public sealed record SavedRuleExecutionIdentity
{
    /// <summary>Creates one exact rule revision over one exact Parent.</summary>
    public SavedRuleExecutionIdentity(
        string ruleId,
        string ruleVersion,
        string contentHash,
        SavedRuleParentIdentity parent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentHash);
        ArgumentNullException.ThrowIfNull(parent);
        ContentHash = CanonicalSha256.IsValid(contentHash)
            ? contentHash
            : throw new ArgumentException(
                "Saved Rule content hash must be 64 lowercase hexadecimal characters.",
                nameof(contentHash));

        RuleId = ruleId;
        RuleVersion = ruleVersion;
        Parent = parent;
    }

    /// <summary>Logical rule id.</summary>
    public string RuleId { get; }

    /// <summary>Published rule version declared by the document.</summary>
    public string RuleVersion { get; }

    /// <summary>Canonical semantic content hash, independent of path and display name.</summary>
    public string ContentHash { get; }

    /// <summary>Exact independently resolved Trusted Parent.</summary>
    public SavedRuleParentIdentity Parent { get; }
}
