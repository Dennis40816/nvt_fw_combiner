// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Compares retained CtrlRAM editor and layout screens across the two firmware sources.</summary>
public sealed partial class ReportReloadParityTests
{
    /// <summary>AB bank editors render the same preserve/edit state and independent fields on both sources.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task CtrlRamAbEditorsScreenMatchesV2Async(bool dark, bool chinese)
    {
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await ExerciseAbEditorsScreenAsync(v2, dark, chinese);
        JsonObject actual = await ExerciseAbEditorsScreenAsync(current, dark, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "CtrlRAM.AB.Editors.Screen");
    }

    /// <summary>Bank keys, inline zoom and an empty IC selector retain paired rows, selections and ranges.</summary>
    [AvaloniaTheory]
    [InlineData(Key.Space, PhysicalKey.Space, false, false)]
    [InlineData(Key.Space, PhysicalKey.Space, true, false)]
    [InlineData(Key.Space, PhysicalKey.Space, false, true)]
    [InlineData(Key.Space, PhysicalKey.Space, true, true)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight, false, false)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight, true, false)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight, false, true)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight, true, true)]
    public async Task CtrlRamBankZoomAndEmptyIcScreenMatchesV2Async(Key key, PhysicalKey physicalKey, bool dark, bool chinese)
    {
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await ExerciseAbLayoutScreenAsync(v2, key, physicalKey, dark, chinese);
        JsonObject actual = await ExerciseAbLayoutScreenAsync(current, key, physicalKey, dark, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "CtrlRAM.AB.Layout.Screen");
    }

    /// <summary>Standard CtrlRAM uses the same real zoom targets and retains its display on an empty IC selection.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamStandardZoomAndEmptyIcScreenMatchesV2Async(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-standard-screen-parity");
        Dictionary<string, string> paths = WriteInputs(workspace, ExperienceIds.CtrlRamReplace,
            "nt51950-fw200-single-auto-prj-676-20260717", "expected-output", "postbuild-normal-ctrlram");
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await ExerciseStandardLayoutScreenAsync(v2, paths, chinese);
        JsonObject actual = await ExerciseStandardLayoutScreenAsync(current, paths, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "CtrlRAM.Standard.Layout.Screen");
    }

    private static async Task LoadAbCtrlRamScreenAsync(MainWindowViewModel model, AbCtrlRamBankSelection banks, bool chinese)
    {
        model.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        model.ShowReplaceCommand.Execute(null);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(model, banks);
        Assert.True(model.Replace.IsAbCtrlRamReference);
        Assert.True(model.Replace.CanBuildReplace, model.Replace.ReplaceReadinessStatus);
        Assert.Equal(banks, Assert.IsType<AbCtrlRamDraftState>(model.Replace.CurrentCtrlRamDraft).Banks);
    }

    private static async Task<JsonObject> ExerciseAbEditorsScreenAsync(MainWindowViewModel model, bool dark, bool chinese)
    {
        await LoadAbCtrlRamScreenAsync(model, AbCtrlRamBankSelection.Both, chinese);
        Assert.True(await model.Replace.RequestCtrlRamBuildSettingsAsync());
        Assert.Equal(2, model.Replace.AbCtrlRamVersionEditors.Count);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(model.Replace.OutputLayout.Current.Panel);
        using OutputLayoutPanelTestHost host = new(panel, width: 980, dark: dark, language: model.Text.Language);
        Uri templates = new("avares://NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml");
        host.Window.Resources.MergedDictionaries.Add(new ResourceInclude(templates) { Source = templates });
        OutputDeliveryConfirmationModal modal = new() { DataContext = model.OutputDelivery, IsOpen = true };
        host.Window.Height = 720;
        host.Window.Content = modal;
        host.Layout();
        JsonObject stages = new() { ["Preserved"] = AbEditorsScreen(model, modal) };
        foreach (CtrlRamFirmwareVersionEditorViewModel editor in model.Replace.AbCtrlRamVersionEditors)
        {
            editor.EditCommand.Execute(null);
        }
        host.Layout();
        TextBox[] fields = [.. modal.GetVisualDescendants().OfType<TextBox>()
            .Where(static field => field.GetVisualAncestors().OfType<Grid>().Any(static grid => grid.Classes.Contains("abVersionEditor")))];
        Assert.Equal(4, fields.Length);
        Assert.True(fields[0].Focus());
        host.Key(Key.Tab, PhysicalKey.Tab);
        Assert.True(fields[1].IsFocused);
        fields[0].Text = "2A";
        fields[1].Text = "0C";
        host.Layout();
        Assert.Equal("2A", model.Replace.AbCtrlRamVersionEditors[0].VersionText);
        Assert.Equal("0C", model.Replace.AbCtrlRamVersionEditors[0].SubVersionText);
        Assert.NotEqual("2A", model.Replace.AbCtrlRamVersionEditors[1].VersionText);
        stages.Add("Edited", AbEditorsScreen(model, modal));
        return stages;
    }

    private static JsonObject AbEditorsScreen(MainWindowViewModel model, Control modal)
    {
        return Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            Replace = ReplaceScreen(model),
            model.Replace.IsCtrlRamFirmwareVersionModalOpen,
            model.Replace.CanConfirmCtrlRamFirmwareVersion,
            model.Replace.CtrlRamFirmwareVersionValidationDetail,
            Editors = model.Replace.AbCtrlRamVersionEditors.Select(static editor => new
            {
                editor.BankId,
                editor.Title,
                editor.CurrentValue,
                editor.CanEdit,
                editor.IsEditSelected,
                editor.IsPreserveSelected,
                editor.Detail,
                editor.Validation,
                editor.HasValidation,
                editor.VersionText,
                editor.SubVersionText,
                CanSelectEdit = editor.EditCommand.CanExecute(null),
                CanSelectPreserve = editor.PreserveCommand.CanExecute(null),
            }),
            model.OutputDelivery.IsOpen,
            model.OutputDelivery.HasCtrlRamOptions,
            model.OutputDelivery.CanConfirm,
            model.OutputDelivery.ValidationMessage,
            Controls = ScreenControls(modal),
        }));
    }

    private static async Task<JsonObject> ExerciseAbLayoutScreenAsync(MainWindowViewModel model,
        Key key, PhysicalKey physicalKey, bool dark, bool chinese)
    {
        await LoadAbCtrlRamScreenAsync(model, AbCtrlRamBankSelection.A, chinese);
        using OutputLayoutPanelTestHost host = new(Assert.IsType<OutputLayoutPanelModel>(model.Replace.OutputLayout.Current.Panel),
            dark: dark, language: model.Text.Language);
        using IDisposable binding = host.Panel.Bind(OutputLayoutPanel.ModelProperty,
            new Binding("Replace.OutputLayout.Current.Panel") { Source = model });
        JsonObject stages = new() { ["Loaded"] = CtrlRamLayoutScreen(model, host) };
        CtrlRamAuthoringDraftState? draft = model.Replace.CurrentCtrlRamDraft;
        AuthoringRevision revision = model.Replace.ReplaceInputAuthoringRevision;
        object? inspection = model.Replace.ReplaceBaseSlot.CurrentInspectionProjection;
        Assert.True(host.Find<RadioButton>(key == Key.Space ? "OutputLayout.Bank.B" : "OutputLayout.Bank.A").Focus());
        host.Key(key, physicalKey, key == Key.Space ? " " : null);
        OutputLayoutPanelModel bankB = Assert.IsType<OutputLayoutPanelModel>(host.Panel.Model);
        Assert.True(bankB.Bank!.IsViewingBankB);
        Assert.True(host.Find<RadioButton>("OutputLayout.Bank.B").IsFocused);
        Assert.Equal("0x40000", bankB.StartAddress);
        Assert.Equal("0x7FFFF", bankB.EndAddress);
        Assert.All(bankB.RowSegments, static segment => Assert.True(segment.RangeStart >= 0x40000));
        Assert.All(bankB.LaneLinks, static link => Assert.True(link.Lane.Start >= 0x40000));
        Assert.DoesNotContain(bankB.RowSegments, static segment => segment.IsSelectedForWrite);
        Assert.Same(draft, model.Replace.CurrentCtrlRamDraft);
        Assert.Equal(revision, model.Replace.ReplaceInputAuthoringRevision);
        Assert.Same(inspection, model.Replace.ReplaceBaseSlot.CurrentInspectionProjection);
        Assert.True(model.Replace.IsCtrlRamBankASelected);
        Assert.True(model.Replace.CanBuildReplace);
        stages.Add("BankB", CtrlRamLayoutScreen(model, host));
        host.Key(Key.Left, PhysicalKey.ArrowLeft);
        Assert.False(Assert.IsType<OutputLayoutPanelModel>(host.Panel.Model).Bank!.IsViewingBankB);
        Assert.True(host.Find<RadioButton>("OutputLayout.Bank.A").IsFocused);
        stages.Add("BankA", CtrlRamLayoutScreen(model, host));
        ExpandFirstCtrlRamZoom(host);
        stages.Add("Zoom", CtrlRamLayoutScreen(model, host));
        model.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        host.Panel.Labels = model.Text;
        host.Layout();
        stages.Add("Relocalized", CtrlRamLayoutScreen(model, host));
        AssertEmptyIcRetainsCtrlRamScreen(model, host);
        stages.Add("EmptyIc", CtrlRamLayoutScreen(model, host));
        return stages;
    }

    private static async Task<JsonObject> ExerciseStandardLayoutScreenAsync(MainWindowViewModel model,
        Dictionary<string, string> paths, bool chinese)
    {
        model.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        OpenReplace(model, ExperienceIds.CtrlRamReplace);
        model.WorkflowSession.SelectedIc = "NT51950";
        model.WorkflowSession.SelectedNumber = "single";
        await model.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            paths[CompositionSlotIds.ReplaceBase], TestContext.Current.CancellationToken);
        await model.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal",
            paths["replace-ctrlram-normal"], TestContext.Current.CancellationToken);
        Assert.True(model.Replace.CanBuildReplace, model.Replace.ReplaceReadinessStatus);
        Assert.True(model.Replace.IsStandardCtrlRamReference);
        using OutputLayoutPanelTestHost host = new(Assert.IsType<OutputLayoutPanelModel>(model.Replace.OutputLayout.Current.Panel),
            language: model.Text.Language);
        JsonObject stages = new() { ["Loaded"] = CtrlRamLayoutScreen(model, host) };
        ExpandFirstCtrlRamZoom(host);
        stages.Add("Zoom", CtrlRamLayoutScreen(model, host));
        AssertEmptyIcRetainsCtrlRamScreen(model, host);
        stages.Add("EmptyIc", CtrlRamLayoutScreen(model, host));
        return stages;
    }

    private static void ExpandFirstCtrlRamZoom(OutputLayoutPanelTestHost host)
    {
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(host.Panel.Model);
        OutputLayoutPreparedLaneLink link = panel.LaneLinks[0];
        OutputLayoutPanelRow row = panel.Rows.First(row => row.Members.Any(member => OutputLayoutRowIdentity.For(member) == link.Row));
        Button group = host.Group(row.Group);
        if (!OutputLayoutPanelTestHost.Body(group).IsVisible)
        {
            group.Command!.Execute(null);
            host.Layout();
        }
        Button header = host.Row(row.Id);
        header.Command!.Execute(null);
        host.Layout();
        CtrlRamZoomBar zoom = Assert.Single(OutputLayoutPanelTestHost.Body(header).GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.True(zoom.IsEffectivelyVisible);
        Assert.Same(link.Zoom, zoom.Data);
        Button target = Assert.Single(zoom.GetVisualDescendants().OfType<Button>(),
            static button => AutomationProperties.GetAutomationId(button) == "CtrlRamZoom.Slice.0");
        target.Command!.Execute(0);
        host.Layout();
        Assert.Equal(0, zoom.SelectedIndex);
        MemoryCoverageSegmentViewModel selected = link.Lane.Ranges[0];
        OutputLayoutPanelRow selectedRow = panel.Rows.First(item => item.Members.Any(member =>
            OutputLayoutRowIdentity.For(member) == OutputLayoutRowIdentity.For(selected)));
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row(selectedRow.Id)).IsVisible);
    }

    private static void AssertEmptyIcRetainsCtrlRamScreen(MainWindowViewModel model, OutputLayoutPanelTestHost host)
    {
        OutputLayoutPanelModel previous = Assert.IsType<OutputLayoutPanelModel>(host.Panel.Model);
        JsonObject before = CtrlRamLayoutScreen(model, host);
        string ic = model.WorkflowSession.SelectedIc;
        model.WorkflowSession.SelectedIc = string.Empty;
        host.Layout();
        Assert.Equal(ic, model.WorkflowSession.SelectedIc);
        Assert.Same(previous, model.Replace.OutputLayout.Current.Panel);
        Assert.Same(previous, host.Panel.Model);
        Assert.Null(previous.Notice);
        Assert.NotEmpty(previous.LaneLinks);
        DeliveredReportComparison.AssertEqual(before, CtrlRamLayoutScreen(model, host), "CtrlRAM.EmptyIc.Retained");
    }

    private static JsonObject CtrlRamLayoutScreen(MainWindowViewModel model, OutputLayoutPanelTestHost host)
    {
        return new JsonObject
        {
            ["Replace"] = ReplaceScreen(model),
            ["Controls"] = ScreenControls(host.Panel),
        };
    }

    private static JsonObject ScreenControls(Control root)
    {
        return Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            Text = root.GetVisualDescendants().OfType<TextBlock>().Select(static text => new
            {
                text.Name,
                text.Text,
                text.IsVisible,
                text.IsEffectivelyVisible,
            }),
            Buttons = root.GetVisualDescendants().OfType<Button>().Select(static button => new
            {
                Id = AutomationProperties.GetAutomationId(button),
                AccessibleName = AutomationProperties.GetName(button),
                button.IsEnabled,
                button.IsVisible,
                button.IsEffectivelyVisible,
                button.IsFocused,
            }),
            Toggles = root.GetVisualDescendants().OfType<ToggleButton>().Select(static toggle => new
            {
                Id = AutomationProperties.GetAutomationId(toggle),
                AccessibleName = AutomationProperties.GetName(toggle),
                toggle.IsChecked,
                toggle.IsVisible,
                toggle.IsEffectivelyVisible,
                toggle.IsEnabled,
                toggle.IsFocused,
            }),
            Fields = root.GetVisualDescendants().OfType<TextBox>().Select(static field => new
            {
                AccessibleName = AutomationProperties.GetName(field),
                field.Text,
                field.IsVisible,
                field.IsEffectivelyVisible,
                field.IsEnabled,
                field.IsFocused,
                field.IsReadOnly,
            }),
            Zoom = root.GetVisualDescendants().OfType<CtrlRamZoomBar>().Select(static zoom => new
            {
                Data = ZoomScreenData(zoom.Data),
                zoom.SelectedIndex,
                zoom.HoveredIndex,
                zoom.IsVisible,
                zoom.IsEffectivelyVisible,
            }),
        }));
    }

    private static JsonObject? ZoomScreenData(CtrlRamZoomData? data)
    {
        // CtrlRamZoomData deliberately exposes only internal members; default JSON would be an empty object.
        return data is null ? null : Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            data.Start,
            data.EndExclusive,
            data.PositionLabel,
            data.AddressSpace,
            data.RangeLabel,
            data.SizeLabel,
            data.Slices,
        }));
    }
}
