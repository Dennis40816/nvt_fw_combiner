using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileModifiedMarksTests
{
    /// <summary>Live marks update on the UI thread; confirmation stays captured and disposal stops observation.</summary>
    [AvaloniaFact]
    public async Task ChangedUpdatesOpenScreensAndOwnerDisposalStopsObservation()
    {
        using var workspace = TempWorkspace.Create("ic-marks-changed");
        var session = new FakeIcFileStateSession(UiPortSample.Empty);
        IcFileStatePresentationViewModel marks;
        bool? uiPublication = null;
        await using (MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            icFileStateSession: session))
        {
            marks = host.Shell.IcFiles;
            host.Shell.WorkflowSession.SelectedIc = "NT51932";
            ShowMatrix(host);
            host.Shell.Settings.SupportMatrix.ShowDeveloperDetails = true;
            SupportMatrixIcRowViewModel originalRow = MatrixRow(host, "NT51932");
            SupportMatrixCellViewModel reviewed = originalRow.Cells[0];
            Assert.Equal(SupportMatrixCellStatus.ReviewedEvidence, reviewed.Status);
            Assert.True(reviewed.IsReviewedEvidence);
            string[] originalCells = [.. originalRow.Cells.Select(static cell => cell.StatusLabel)];
            await OpenConfirmationAsync(host, workspace);
            Border reviewedCell = Assert.Single(host.Window.GetVisualDescendants().OfType<Border>(),
                control => control.Classes.Contains("supportMatrixCell") && ReferenceEquals(control.DataContext, reviewed));
            Assert.Contains("reviewed", reviewedCell.Classes);
            marks.PropertyChanged += (_, _) => uiPublication = Dispatcher.UIThread.CheckAccess();
            session.QueueReload(ModifiedSnapshot(new FakeIcFileStateSession()));
            await Task.Run(async () => { _ = await session.ReloadAsync(TestContext.Current.CancellationToken); },
                TestContext.Current.CancellationToken);
            host.Render();
            Assert.True(uiPublication);
            Assert.True(marks.SelectedChoice!.IsUserModified);
            ComboBox picker = Picker(host);
            Assert.Equal("NT51932, Modified", AutomationProperties.GetName(picker));
            Label selectedBadge = Assert.Single(Assert.IsType<Grid>(picker.Parent).Children.OfType<Label>());
            Assert.True(selectedBadge.IsVisible);
            Assert.Same(originalRow, MatrixRow(host, "NT51932"));
            Assert.True(originalRow.FileMark!.IsUserModified);
            Assert.Equal(host.Shell.Text.SupportMatrixContractOnlyLabel, MatrixRow(host, "NT51932").Cells[0].StatusLabel);
            Assert.Equal(SupportMatrixCellStatus.ReviewedEvidence, reviewed.Status);
            Assert.False(reviewed.IsReviewedEvidence);
            Assert.True(reviewed.IsContractOnly);
            Assert.DoesNotContain("reviewed", reviewedCell.Classes);
            Assert.Contains("contract", reviewedCell.Classes);
            Assert.False(host.Shell.OutputDelivery.IsIcFileModified);
            Assert.False(Confirmation(host).FindControl<Border>("IcFileWarning")!.IsVisible);
            Assert.Empty(host.Shell.OutputDelivery.IcFileChanges);

            session.QueueReload(new IcFileStateSnapshot([], []));
            _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
            host.Render();
            Assert.False(marks.SelectedChoice.IsUserModified);
            Assert.False(selectedBadge.IsVisible);
            Assert.Equal(originalCells, MatrixRow(host, "NT51932").Cells.Select(static cell => cell.StatusLabel));
            Assert.True(reviewed.IsReviewedEvidence);
            Assert.False(reviewed.IsContractOnly);
            Assert.Contains("reviewed", reviewedCell.Classes);
            Assert.DoesNotContain("contract", reviewedCell.Classes);
            Assert.False(host.Shell.OutputDelivery.IsIcFileModified);
            Assert.False(host.Shell.OutputDelivery.ShowsIcFileChanges);
            Assert.Empty(host.Shell.OutputDelivery.IcFileChanges);

            // A user source shadow is modified even when it publishes no scalar differences.
            session.QueueReload(new IcFileStateSnapshot(
                [new IcFileState("NT51932", "user/ic.yaml", IcFileOrigin.UserFile, [])], []));
            _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
            host.Render();
            Assert.True(marks.SelectedChoice.IsUserModified);
            Assert.False(host.Shell.OutputDelivery.IsIcFileModified);
            Assert.Empty(host.Shell.OutputDelivery.IcFileChanges);
            host.Shell.OutputDelivery.CancelCommand.Execute(null);
            host.Shell.CloseSettingsCommand.Execute(null);
        }
        uiPublication = null;
        session.QueueReload(new IcFileStateSnapshot([], []));
        _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(uiPublication);
        Assert.True(marks.SelectedChoice!.IsUserModified);
    }

    /// <summary>A queued older event reads the current publication after a newer UI-thread update.</summary>
    [AvaloniaFact]
    public async Task QueuedOlderPublicationCannotOverwriteNewerUiPublication()
    {
        using var workspace = TempWorkspace.Create("ic-marks-order");
        var session = new FakeIcFileStateSession(UiPortSample.Empty);
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            icFileStateSession: session);
        host.Shell.WorkflowSession.SelectedIc = "NT51932";
        IcFileStateSnapshot older = ModifiedSnapshot(new FakeIcFileStateSession());
        session.QueueReload(older);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var publisher = new Thread(() => { _ = session.ReloadAsync(cancellationToken).AsTask(); });
        publisher.Start();
        // Join keeps the dispatcher from delivering A before B is applied below.
        Assert.True(publisher.Join(TimeSpan.FromSeconds(10)));
        Assert.Same(older, session.Current);
        Assert.False(host.Shell.IcFiles.IsSelectedModified);

        IcFileStateSnapshot newer = new(
            [older.Files[1] with { Origin = IcFileOrigin.BuiltIn, Changes = [] }], []);
        session.QueueReload(newer);
        _ = await session.ReloadAsync(cancellationToken);
        Assert.False(host.Shell.IcFiles.IsSelectedModified);
        host.Render();
        Assert.Same(newer, session.Current);
        Assert.False(host.Shell.IcFiles.IsSelectedModified);
        Assert.Equal("NT51932", AutomationProperties.GetName(Picker(host)));
        AssertNoVisibleBadge(host.Window);
    }

    /// <summary>Confirmation captures once per opening, including identical user shadows and localization.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmationKeepsCapturedChangesUntilReopened(bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("ic-marks-frozen");
        var session = new FakeIcFileStateSession();
        session.QueueReload(ModifiedSnapshot(session));
        _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: darkChinese, chinese: darkChinese, icFileStateSession: session);
        await OpenConfirmationAsync(host, workspace);
        OutputDeliveryConfirmationViewModel delivery = host.Shell.OutputDelivery;
        IcFileChangeRow[] captured = [.. delivery.IcFileChanges];
        Assert.Equal(3, captured.Length);
        delivery.AreIcFileChangesExpanded = true;

        session.QueueReload(new IcFileStateSnapshot(
            [new IcFileState("NT51932", "user/ic.yaml", IcFileOrigin.UserFile, [])], []));
        _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
        host.Render();
        Assert.Empty(host.Shell.IcFiles.SelectedChoice!.State!.Changes);
        Assert.Equal(captured, delivery.IcFileChanges);
        Assert.True(delivery.IsIcFileModified);
        Assert.True(delivery.ShowsIcFileChanges);
        Assert.True(delivery.CanConfirm);

        delivery.CancelCommand.Execute(null);
        await OpenConfirmationAsync(host, workspace);
        Assert.True(delivery.IsIcFileModified);
        Assert.Empty(delivery.IcFileChanges);
        Assert.False(delivery.AreIcFileChangesExpanded);
        string warning = darkChinese ? "此 IC 檔案已標記為使用者修改。" : "This IC file is marked as user-modified.";
        _ = Assert.Single(Confirmation(host).GetVisualDescendants().OfType<TextBlock>(),
            control => control.IsEffectivelyVisible && control.Text == warning);

        session.QueueReload(new IcFileStateSnapshot([], []));
        _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
        host.Render();
        Assert.False(host.Shell.IcFiles.IsSelectedModified);
        Assert.True(delivery.IsIcFileModified);
        Assert.True(Confirmation(host).FindControl<Border>("IcFileWarning")!.IsEffectivelyVisible);
        delivery.CancelCommand.Execute(null);
        await OpenConfirmationAsync(host, workspace);
        Assert.False(delivery.IsIcFileModified);
        Assert.Empty(delivery.IcFileChanges);
        Assert.False(Confirmation(host).FindControl<Border>("IcFileWarning")!.IsEffectivelyVisible);
        delivery.CancelCommand.Execute(null);
    }
}
