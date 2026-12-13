using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Locks the Application-owned Saved Rule import and execution-authorization lifecycle.</summary>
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
        Assert.False(SavedRuleLifecycle.IsExecutionAuthorized(
            snapshot.Identity,
            snapshot));
    }

    /// <summary>Only the exact approved and evidenced immutable Catalog publication can execute.</summary>
    [Fact]
    public void ExactTrustedCatalogPublicationIsExecutionAuthorized()
    {
        SavedRuleExecutionIdentity identity = Identity("a");
        var catalog = new SavedRuleLifecycleSnapshot(
            identity,
            SavedRuleStorageKind.TrustedCatalog,
            SavedRuleLifecycleState.Published,
            hasApproval: true,
            hasEvidence: true,
            isTrusted: true);

        Assert.True(SavedRuleLifecycle.IsExecutionAuthorized(identity, catalog));
        Assert.False(SavedRuleLifecycle.IsExecutionAuthorized(Identity("b"), catalog));
    }

    /// <summary>External callers cannot self-attest lifecycle trust into an execution policy.</summary>
    [Fact]
    public void ExecutionPolicyDoesNotExposeTrustedLifecycleConstructor()
    {
        Assert.DoesNotContain(
            typeof(GeneralSavedRuleResourcePolicy).GetConstructors(),
            constructor => constructor.GetParameters().Any(parameter =>
                parameter.ParameterType == typeof(SavedRuleLifecycleSnapshot)));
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
