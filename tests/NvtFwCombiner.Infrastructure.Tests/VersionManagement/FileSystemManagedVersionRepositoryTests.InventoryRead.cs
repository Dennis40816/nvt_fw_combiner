using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class FileSystemManagedVersionRepositoryTests
{
    /// <summary>Factories expose only coherent success and unavailable inventory states.</summary>
    [Fact]
    public void InventoryReadResultFactoriesProduceCoherentStates()
    {
        ManagedVersionInventoryReadResult success = ManagedVersionInventoryReadResult.Success(
            ManagedVersionInventory.Create([]));
        ManagedVersionInventoryReadResult unavailable = ManagedVersionInventoryReadResult.Unavailable();

        Assert.True(success.IsSuccess);
        Assert.NotNull(success.Inventory);
        Assert.Equal(ManagedVersionInventoryReadIssue.None, success.Issue);
        Assert.False(unavailable.IsSuccess);
        Assert.Null(unavailable.Inventory);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, unavailable.Issue);
        _ = Assert.Throws<ArgumentNullException>(() => ManagedVersionInventoryReadResult.Success(null!));
    }

    private static ManagedVersionInventory RequireInventory(
        ManagedVersionInventoryReadResult result)
    {
        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.Equal(ManagedVersionInventoryReadIssue.None, result.Issue);
        return Assert.IsType<ManagedVersionInventory>(result.Inventory);
    }
}
