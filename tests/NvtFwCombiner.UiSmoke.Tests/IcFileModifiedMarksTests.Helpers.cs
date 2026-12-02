using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileModifiedMarksTests
{
    private static IcFileStateSnapshot ModifiedSnapshot(FakeIcFileStateSession session)
    {
        IcFileState modified = session.Current.Files[1] with
        {
            IcId = "NT51932",
            Changes = [.. session.Current.Files[1].Changes,
                new("added", IcFileOrigin.UserFile, new IcFileLocation("user/ic.yaml", null, null),
                    null, new RuleValue.Text("custom")),
                new("removed", IcFileOrigin.Override, new IcFileLocation("user/ic.yaml", 9, 2),
                    new RuleValue.Flag(false), null)],
        };
        // A populated change list never makes a BuiltIn origin modified.
        IcFileState builtIn = session.Current.Files[0] with { IcId = "NT51929", Changes = modified.Changes };
        return new IcFileStateSnapshot([builtIn, modified], []);
    }

    private static ComboBox Picker(MergeOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<ComboBox>(),
            static picker => picker.Name == "WorkflowIcPicker");
    }

    private static void ShowMatrix(MergeOutputLayoutTestHost host)
    {
        host.Shell.OpenSettingsCommand.Execute(null);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.SupportMatrix);
        host.Render();
    }

    private static SupportMatrixIcRowViewModel MatrixRow(MergeOutputLayoutTestHost host, string icId)
    {
        return Assert.Single(host.Shell.Settings.SupportMatrix.IcRows, row => row.IcId == icId);
    }

    private static OutputDeliveryConfirmationModal Confirmation(MergeOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
    }

    private static void AssertNoVisibleBadge(Control surface)
    {
        Assert.DoesNotContain(surface.GetVisualDescendants().OfType<Label>(),
            static label => label.Classes.Contains("icFileModifiedBadge") && label.IsEffectivelyVisible);
    }

    private static void AssertVisibleBadge(Control surface, string text)
    {
        Label badge = Assert.Single(surface.GetVisualDescendants().OfType<Label>(),
            static label => label.Classes.Contains("icFileModifiedBadge") && label.IsEffectivelyVisible);
        Assert.Equal(text, badge.Content);
        Assert.Equal(text, AutomationProperties.GetName(badge));
        Assert.True(badge.Bounds.Width > 0);
        Assert.True(badge.Bounds.Height > 0);
        Assert.InRange(badge.Bounds.Right, 0, surface.Bounds.Width);
    }

    /// <summary>Every IC name stays on one centre line; the badge sits beside it, uncut and level with it.</summary>
    private static void AssertBadgeLeavesNamesAligned(MergeOutputLayoutTestHost host, Border modified)
    {
        Border[] headers = [.. host.Window.GetVisualDescendants().OfType<Border>()
            .Where(static border => border.Classes.Contains("supportMatrixIcHeader") && border.DataContext is SupportMatrixIcRowViewModel)];
        Assert.True(headers.Length > 1);
        double[] centres = [.. headers.Select(header => InWindow(Name(header), host.Window).Center.X - InWindow(header, host.Window).Left)];
        Assert.All(centres, centre => Assert.InRange(Math.Abs(centre - (modified.Bounds.Width / 2)), 0, 1));

        Label badge = Assert.Single(modified.GetVisualDescendants().OfType<Label>(),
            static label => label.Classes.Contains("icFileModifiedBadge"));
        Rect name = InWindow(Name(modified), host.Window);
        Rect mark = InWindow(badge, host.Window);
        Assert.True(mark.Left >= name.Right);
        Assert.True(mark.Right <= InWindow(modified, host.Window).Right);
        Assert.InRange(Math.Abs(mark.Center.Y - name.Center.Y), 0, 1);
        // A badge squeezed by its column also reports a squeezed desired size, so measure it again without a limit.
        double shown = badge.Bounds.Width;
        badge.Measure(Size.Infinity);
        double natural = badge.DesiredSize.Width - badge.Margin.Left;
        Assert.True(shown >= natural - 0.5, $"The badge shows {shown} of its {natural} wide text.");

        static TextBlock Name(Border header)
        {
            string id = Assert.IsType<SupportMatrixIcRowViewModel>(header.DataContext).IcId;
            return Assert.Single(header.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == id);
        }

        static Rect InWindow(Visual visual, Window window)
        {
            return new Rect(visual.TranslatePoint(default, window)!.Value, visual.Bounds.Size);
        }
    }

    private static string Theme(bool darkChinese)
    {
        return darkChinese ? "dark-zh" : "light-en";
    }

    private static async Task OpenConfirmationAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace)
    {
        host.Shell.WorkflowSession.SelectedIc = "NT51932";
        CompositionHostServices services = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        // Reuse the accepted synthetic AB proposal fixture; no output is built or delivered.
        byte[] bytes = new byte[0x40000];
        bytes[0x36001] = 0xFF;
        bytes[0x36017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(bytes, 0x36FFC);
        string path = workspace.PathFor("shared.bin");
        CompiledAuthoringSessionPreparation prepared = services.AbMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51932", null,
            [new("tp-a-input", path, bytes), new("tp-b-input", path, bytes)], AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded);
        CompositionOutputBundleProposal proposal = await services.CompositionOutputNaming.PrepareBundleProposalAsync(
            prepared.Snapshot!, TestContext.Current.CancellationToken);
        host.Shell.OutputDelivery.Open(new OutputDeliveryRequest(proposal, false, null, () => true,
            null, null, null, _ => Task.CompletedTask));
        host.Render();
    }
}
