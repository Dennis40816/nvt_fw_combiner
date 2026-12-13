using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Checks the lifecycle assigned to an imported rule.</summary>
public sealed class SavedRuleLifecycleTests
{
    /// <summary>Import transfers bytes but never trust or publication state.</summary>
    [Fact]
    public void ImportedRuleStartsAsUntrustedDraft()
    {
        SavedRuleLifecycleSnapshot snapshot = SavedRuleLifecycle.Import(Identity("a"));

        Assert.Equal(SavedRuleStorageKind.Imported, snapshot.StorageKind);
        Assert.Equal(SavedRuleLifecycleState.Draft, snapshot.State);
        Assert.False(snapshot.HasApproval);
        Assert.False(snapshot.HasEvidence);
        Assert.False(snapshot.IsTrusted);
    }

    private static SavedRuleExecutionIdentity Identity(string hashSeed)
    {
        string hash = new(hashSeed[0], 64);
        return new SavedRuleExecutionIdentity(
            "copy-display-window",
            "1.0.0",
            hash,
            new SavedRuleParentIdentity(
                "bundle",
                "1.0.0",
                new string('b', 64),
                "profile",
                "1.0.0",
                new string('c', 64),
                "family",
                "1.0.0",
                new string('d', 64),
                "map"));
    }
}
