// Copyright (c) 2026 Dennis Liu. All rights reserved.

using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using VersionDeleteOperationIssue = Nvt.Core.Launcher.Coordination.VersionDeleteOperationIssue;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Persistence;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionDamageReason = Nvt.Core.Launcher.Activation.ManagedVersionDamageReason;
using ManagedVersionIntegrity = Nvt.Core.Launcher.Activation.ManagedVersionIntegrity;
using ManagedVersionInventory = Nvt.Core.Launcher.Activation.ManagedVersionInventory;
using ManagedVersionInventoryReadResult = Nvt.Core.Launcher.Activation.ManagedVersionInventoryReadResult;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Preserves the distinction between a delete result and its published inventory.</summary>
public sealed partial class VersionManagementExperienceTests
{
    /// <summary>A rejected delete returns its second observation without publishing it for the next check.</summary>
    [Theory]
    [InlineData(VersionDeleteOperationIssue.PolicyBlocked)]
    [InlineData(VersionDeleteOperationIssue.RollbackConfirmationRequired)]
    [InlineData(VersionDeleteOperationIssue.StateUnavailable)]
    public async Task RejectedDeleteReturnsSecondInventoryWithoutPublishingIt(VersionDeleteOperationIssue issue)
    {
        VersionManagerState initial = State([Admission("0.10.5"), Admission("0.10.4")], "0.10.5", "0.10.4");
        TransactionRepository repository = new(initial.Admissions);
        ManagedVersionInventory first = (await repository.InventoryAsync("managed-root", initial.Admissions,
            initial.ActiveVersion, initial.LastKnownGoodVersion, null, TestContext.Current.CancellationToken)).Inventory!;
        ManagedVersionInventory second = ManagedVersionInventory.Create(first.Versions.Select(row => row with
        {
            Integrity = ManagedVersionIntegrity.Damaged,
            DamageReason = ManagedVersionDamageReason.ContentMismatch,
        }));
        repository.Inventories.Enqueue(ManagedVersionInventoryReadResult.Success(first));
        repository.Inventories.Enqueue(ManagedVersionInventoryReadResult.Success(first));
        repository.Inventories.Enqueue(ManagedVersionInventoryReadResult.Success(second));
        IVersionManagerStateStore store = issue == VersionDeleteOperationIssue.StateUnavailable
            ? new FailingStateStore(initial, failOnSave: 1) : new MemoryStateStore(initial);
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new FixedCatalogSource(Catalog("0.10.6")), repository);
        _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);

        VersionDeleteOperationResult deleted = await experience.DeleteAsync(
            ManagedAppVersion.Parse(issue == VersionDeleteOperationIssue.PolicyBlocked ? "0.10.5" : "0.10.4"),
            rollbackLossConfirmed: issue == VersionDeleteOperationIssue.StateUnavailable,
            TestContext.Current.CancellationToken);
        VersionManagementSnapshot published = await experience.CheckAsync(isAutomatic: false, TestContext.Current.CancellationToken);

        Assert.Equal(issue, deleted.OperationIssue);
        Assert.Equal(second.Versions, deleted.Snapshot.Inventory.Versions);
        Assert.Equal(first.Versions, published.Inventory.Versions);
    }
}
