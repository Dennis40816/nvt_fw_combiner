using System.Xml.Linq;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Visible actions share the Open-pill language while structural controls keep explicit geometry.</summary>
    [Fact]
    public void SemanticButtonsShareOpenPillsAndKeepExplicitStructuralGeometry()
    {
        AssertCoreButtonIncludes();
        foreach (XElement button in ReadPresentationXamlFiles().Select(XDocument.Parse)
                     .SelectMany(document => document.Descendants()).Where(element => element.Name.LocalName == "Button"))
        {
            string[] classes = ((string?)button.Attribute("Classes") ?? "").Split(' ');
            if (!classes.Any(CoreButtonRoles.Contains)) { continue; }
            Assert.Null(button.Attribute("CornerRadius"));
            Assert.Null(button.Attribute("BorderThickness"));
            Assert.Null(button.Attribute("Background"));
            Assert.Null(button.Attribute("BorderBrush"));
            Assert.Null(button.Attribute("FontWeight"));
            if (classes.Contains("railAction")) { Assert.Contains("floating", classes); }
        }
        var modal = XDocument.Parse(ReadPresentationFile("Views/HexEditorSaveModal.axaml"));
        AssertCoreRole(Assert.Single(modal.Descendants(), button =>
            (string?)button.Attribute("Click") == "ConfirmHexEditorSaveButton_OnClick"), "actionPrimary");
        foreach (string path in new[] { "Resources/SettingsEventBufferFormatPageTemplate.axaml", "Resources/SettingsToolchainPageTemplate.axaml" })
        {
            XElement[] discards = [.. XDocument.Parse(ReadPresentationFile(path)).Descendants().Where(button =>
                button.Name.LocalName == "Button" && ((string?)button.Attribute("Content"))?.Contains("DiscardChangesLabel", StringComparison.Ordinal) == true)];
            Assert.NotEmpty(discards);
            Assert.All(discards, button => AssertCoreRole(button, "actionDanger"));
        }
    }

    /// <summary>Every production button declares a project-owned visual role instead of silently using a raw default.</summary>
    [AvaloniaFact]
    public void EveryButtonDeclaresAnOwnedVisualRole()
    {
        var mainWindow = XDocument.Parse(ReadPresentationFile("MainWindow.axaml"));
        XElement windowStyles = Assert.Single(mainWindow.Descendants(), element =>
            element.Name.LocalName == "Window.Styles");
        XElement buttonStyleInclude = Assert.Single(windowStyles.Elements(), element =>
            element.Name.LocalName == "StyleInclude" &&
            (string?)element.Attribute("Source") ==
            "avares://NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml");
        Assert.Equal(
            "avares://NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml",
            (string?)buttonStyleInclude.Attribute("Source"));

        string styles = ReadPresentationFile("Styles/MainWindowButtonStyles.axaml");
        AssertCoreButtonIncludes();
        // The edited-blocks count keeps its caution ring: it marks unsaved edits, not a kind of button.
        Assert.Contains("NfcToolCautionBorderBrush", ExtractStyle(
            ReadPresentationFile("Styles/MainWindowControlStyles.axaml"), "Button.hexChangedBlockNavigator"), StringComparison.Ordinal);
        string[] retained = ["workflowEntry", "reportListRow", "sourceAddAction", "issueListRow", "hexChangedBlockNavigator"];
        foreach (XElement button in ReadPresentationXamlFiles().Select(XDocument.Parse)
                     .SelectMany(document => document.Descendants()).Where(element =>
                         element.Name.LocalName is "Button" or "ToggleButton" or "RepeatButton" or "DropDownButton" or "MergeIssueToggleButton"))
        {
            Assert.Null(button.Attribute("Theme"));
            Assert.Null(button.Attribute("FocusAdorner"));
            string[] classes = ((string?)button.Attribute("Classes") ?? "").Split(' ');
            bool conditionalRole = button.Attribute("Classes.actionPrimary") is not null &&
                button.Attribute("Classes.actionDanger") is not null;
            if (button.Name.LocalName == "DropDownButton")
            {
                Assert.Contains("bankScope", classes);
                continue;
            }
            Assert.True(classes.Any(CoreButtonRoles.Contains) || classes.Any(retained.Contains) || conditionalRole,
                $"Every action needs a Core role or a named unsupported composite: {button}");
            if (!classes.Any(CoreButtonRoles.Contains)) { continue; }
            Assert.Null(button.Attribute("CornerRadius"));
            Assert.Null(button.Attribute("BorderThickness"));
            Assert.Null(button.Attribute("FontWeight"));
            if (classes.Contains("actionGhost")) { Assert.Contains("flat", classes); }
            if (classes.Contains("actionIconButton") || classes.Contains("actionGhost") || classes.Contains("floating")) { continue; }
            string action = string.Join(" ", button.Attributes().Select(attribute => attribute.Value));
            bool danger = classes.Contains("danger") || action.Contains("Discard", StringComparison.Ordinal) ||
                action.Contains("ConfirmEventBufferFormatClose", StringComparison.Ordinal) || action.Contains("ConfirmToolchainClose", StringComparison.Ordinal) ||
                action.Contains("RestoreDefaults", StringComparison.Ordinal) || action.Contains("SelectBundledToolchain", StringComparison.Ordinal);
            bool neutral = action.Contains("Cancel", StringComparison.Ordinal) || action.Contains("CloseLabel", StringComparison.Ordinal) ||
                action.Contains("KeepEditing", StringComparison.Ordinal) || action.Contains("DismissCommand", StringComparison.Ordinal);
            AssertCoreRole(button, danger ? "actionDanger" : neutral ? "actionNeutral" : "actionPrimary");
        }

        XElement[] settingsNavigationItems =
        [
            .. ReadPresentationXamlFiles()
                .Select(XDocument.Parse)
                .SelectMany(document => document.Descendants())
                .Where(element =>
                    element.Name.LocalName == "RadioButton" &&
                    ((string?)element.Attribute("Classes"))?.Split(' ').Contains("settingsNavItem") == true),
        ];
        // Six Settings destinations and the two Message Center views share one rail item role.
        Assert.Equal(8, settingsNavigationItems.Length);
        Assert.All(settingsNavigationItems, static item =>
        {
            Assert.Null(item.Attribute("Theme"));
            Assert.Null(item.Attribute("FocusAdorner"));
        });

        string radioOwner = ExtractStyle(styles, "RadioButton.settingsNavItem");
        Assert.Contains("Theme\" Value=\"{StaticResource NfcSemanticButtonTheme}", radioOwner, StringComparison.Ordinal);
        Assert.Contains("FocusAdorner\" Value=\"{x:Null}", radioOwner, StringComparison.Ordinal);
        string selectedNavigationStyle = ExtractStyle(
            styles,
            "RadioButton.settingsNavItem.selected /template/ ContentPresenter#PART_ContentPresenter");
        // Selection is a pale fill with a left bar; the solid accent fill is gone.
        Assert.Contains(
            "NfcAccentSurfaceBrush",
            selectedNavigationStyle,
            StringComparison.Ordinal);
        Assert.Contains(
            "NfcAccentStrongBrush",
            ExtractStyle(styles, "RadioButton.settingsNavItem.selected"),
            StringComparison.Ordinal);
        Assert.DoesNotContain("Property=\"BorderThickness\"", radioOwner, StringComparison.Ordinal);
        Assert.Contains(
            "BorderThickness\" Value=\"2",
            ExtractStyle(
                styles,
                "RadioButton.settingsNavItem:focus-visible /template/ ContentPresenter#PART_ContentPresenter"),
            StringComparison.Ordinal);

        var navigationItem = new RadioButton
        {
            Content = "General",
            IsChecked = true,
        };
        navigationItem.Classes.Add("semanticAction");
        navigationItem.Classes.Add("command");
        navigationItem.Classes.Add("settingsNavItem");
        navigationItem.Classes.Add("selected");
        var styleHost = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
        };
        styleHost.Styles.Add(new StyleInclude(ProductionButtonStylesUri)
        {
            Source = ProductionButtonStylesUri,
        });
        styleHost.Content = navigationItem;
        styleHost.Measure(new Size(188, 100));
        styleHost.Arrange(new Rect(0, 0, 188, 100));

        Assert.NotNull(navigationItem.Theme);
        Assert.Null(navigationItem.FocusAdorner);
        Assert.Equal(40, navigationItem.MinHeight);
        Assert.Equal(new Thickness(12, 0), navigationItem.Padding);
        Assert.Equal(HorizontalAlignment.Stretch, navigationItem.HorizontalAlignment);
        Assert.Equal(HorizontalAlignment.Stretch, navigationItem.HorizontalContentAlignment);
        ISelectionItemProvider selectionItem = Assert.IsType<ISelectionItemProvider>(
            ControlAutomationPeer.CreatePeerForElement(navigationItem),
            exactMatch: false);
        Assert.True(selectionItem.IsSelected);
        ContentPresenter presenter = Assert.Single(
            navigationItem.GetVisualDescendants().OfType<ContentPresenter>(),
            static candidate => candidate.Name == "PART_ContentPresenter");
        Assert.Equal(new CornerRadius(6), presenter.CornerRadius);
        Assert.True(Avalonia.Application.Current!.TryGetResource(
            "NfcAccentSurfaceBrush",
            ThemeVariant.Light,
            out object? selectedSurface));
        Assert.Equal(
            Assert.IsType<SolidColorBrush>(selectedSurface).Color,
            Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color);
        Border selectionBar = Assert.Single(
            navigationItem.GetVisualDescendants().OfType<Border>(),
            static candidate => candidate.Name == "PART_SelectionBar");
        Assert.True(selectionBar.IsVisible);
        Assert.Equal(2, selectionBar.Bounds.Width);

        var ordinaryAction = new Button { Content = "Browse" };
        ordinaryAction.Classes.Add("semanticAction");
        ordinaryAction.Classes.Add("secondary");
        ordinaryAction.Classes.Add("actionPrimary");
        var ordinaryHost = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = ordinaryAction,
        };
        ordinaryHost.Styles.Add(new StyleInclude(ProductionButtonStylesUri)
        {
            Source = ProductionButtonStylesUri,
        });
        ordinaryHost.Measure(new Size(188, 100));
        ordinaryHost.Arrange(new Rect(0, 0, 188, 100));
        Border ordinaryPresenter = CoreButtonFrame(ordinaryAction);
        Assert.DoesNotContain(ordinaryAction.GetVisualDescendants().OfType<Border>(),
            candidate => candidate.Name == "PART_SelectionBar");
        Assert.Equal(new Thickness(1), ordinaryAction.BorderThickness);
        Assert.Equal(new Thickness(1), ordinaryPresenter.BorderThickness);
        Assert.Equal(new CornerRadius(999), ordinaryAction.CornerRadius);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(ordinaryPresenter.Background, exactMatch: false).Color.A);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(ordinaryPresenter.BorderBrush, exactMatch: false).Color.A);
    }

    /// <summary>Each button keeps its role, including the two states that share the Hex Editor picker.</summary>
    [Theory]
    [InlineData("Views/HexEditorPanel.axaml", "Click", "OpenHexEditorSourceButton_OnClick", "semanticAction secondary actionPrimary", "semanticAction sourceAddAction")]
    [InlineData("Views/FirmwareSlotCard.axaml", "Name", "BrowseButton", "semanticAction browseAction actionIconButton")]
    [InlineData("Resources/SettingsEventBufferFormatPageTemplate.axaml", "Command", "{Binding Settings.ConfirmEventBufferFormatCloseCommand}", "semanticAction secondary actionDanger")]
    [InlineData("Resources/SettingsToolchainPageTemplate.axaml", "Command", "{Binding Settings.ConfirmToolchainCloseCommand}", "semanticAction secondary actionDanger")]
    [InlineData("Views/AbSameTpConflictModal.axaml", "Command", "{Binding KeepTpBForAbSameTpCommand}", "semanticAction secondary actionPrimary")]
    [InlineData("Views/AbSameTpConflictModal.axaml", "Command", "{Binding KeepTpAForAbSameTpCommand}", "semanticAction primary actionPrimary")]
    [InlineData("Resources/SettingsVersionPageTemplate.axaml", "Command", "{Binding Settings.BeginEditUpdateSourceCommand}", "semanticAction inlineEdit sourceEditButton actionIconButton")]
    [InlineData("MainWindow.axaml", "Name", "LocalStateSaveRetryButton", "semanticAction inlineEdit actionPrimary")]
    [InlineData("Views/ReportCodeBlockView.axaml", "ReportCopyAction.Text", "{Binding Text, ElementName=Root}", "semanticAction secondary iconButton codeBlockCopy actionIconButton")]
    [InlineData("Resources/MainWindowReportAuditTemplates.axaml", "Name", "RawReportCopyButton", "semanticAction secondary iconButton codeBlockCopy actionIconButton")]
    [InlineData("Resources/MainWindowShellPanels.axaml", "Command", "{Binding GoBackCommand}", "semanticAction iconButton shellBack actionIconButton")]
    [InlineData("Resources/MainWindowPageTemplates.axaml", "Command", "{ReflectionBinding $parent[Window].DataContext.Settings.RequestVersionPrimaryActionCommand}", "semanticAction secondary actionPrimary")]
    [InlineData("Resources/SettingsEventBufferFormatPageTemplate.axaml", "Command", "{Binding $parent[ItemsControl].DataContext.RemoveRecognitionValueCommand}", "textAction danger actionDanger actionIconButton")]
    [InlineData("Views/HexEditorPanel.axaml", "Command", "{Binding GoToCommand}", "semanticAction inlineEdit iconButton hexGoToAddress actionIconButton")]
    [InlineData("Views/HexEditorPanel.axaml", "Command", "{Binding FindAsciiCommand}", "semanticAction inlineEdit iconButton hexAsciiSearch actionIconButton")]
    [InlineData("Views/HexEditorPanel.axaml", "Command", "{Binding UndoCommand}", "semanticAction inlineEdit iconButton hexInspectorAction actionIconButton")]
    [InlineData("Views/HexEditorPanel.axaml", "Command", "{Binding RedoCommand}", "semanticAction inlineEdit iconButton hexInspectorAction actionIconButton")]
    [InlineData("Views/HexEditorPanel.axaml", "Command", "{Binding RequestSaveCommand}", "semanticAction inlineEdit iconButton hexInspectorAction actionIconButton")]
    public void ButtonActionsDeclareTheirExistingRole(string path, string attribute, string value, params string[] expectedClasses)
    {
        var document = XDocument.Parse(ReadPresentationFile(path));
        IEnumerable<XElement> buttons = document.Descendants().Where(element =>
            element.Name.LocalName == "Button" && element.Attributes().Any(candidate =>
                candidate.Name.LocalName == attribute && candidate.Value == value));

        Assert.Equal(expectedClasses, buttons.Select(button => (string?)button.Attribute("Classes")));
    }

    /// <summary>Real windows retain icon hit sizes and expose the previously uncaptured role states in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ButtonRolesPreserveHitSizesAndRenderMissingStates(bool dark)
    {
        using var workspace = TempWorkspace.Create("button-role-captures");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        MainWindowViewModel shell = host.Shell;
        string theme = dark ? "dark" : "light";
        shell.ShowHexEditorCommand.Execute(null);
        await shell.HexEditorWorkspace.LoadAsync(workspace.Write("buttons.bin", new byte[256]), TestContext.Current.CancellationToken);
        host.Render();
        HexEditorPanel editor = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>(),
            control => control.IsEffectivelyVisible);
        Button[] icons = [.. editor.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("iconButton"))];
        Assert.Equal(5, icons.Length);
        foreach (Button icon in icons)
        {
            Size hitSize = icon.Bounds.Size;
            _ = icon.Classes.Remove("inlineEdit");
            host.Render();
            Assert.Equal(hitSize, icon.Bounds.Size);
            icon.Classes.Add("inlineEdit");
            host.Render();
            Avalonia.Controls.Shapes.Path glyph = Assert.Single(icon.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
            Assert.True(glyph.IsEffectivelyVisible && glyph.Bounds.Width > 0 && glyph.Bounds.Height > 0);
            Assert.True(Assert.IsType<ISolidColorBrush>(glyph.Stroke, exactMatch: false).Color.A > 0);
        }
        _ = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
            button => button.IsEffectivelyVisible && button.Classes.Contains("primary"));
        host.Capture($"button-roles-hex-{theme}");

        shell.Navigation.RequestExitConfirmation(static () => { }, shell.HasSelectedFiles, hasSettingsDraft: false);
        host.Render();
        Button navigate = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == shell.Navigation.ConfirmNavigationAndClearCommand);
        Assert.True(navigate.IsEffectivelyVisible);
        string[] navigationRoles = [.. navigate.Classes.Where(role => role is "actionPrimary" or "actionDanger")];
        Assert.Equal(["actionDanger"], navigationRoles);
        shell.Navigation.CancelNavigationClearCommand.Execute(null);
        foreach ((ShellPage Target, string Role, string State) transition in new[]
        {
            (ShellPage.Merge, "actionPrimary", "leave-editor"),
            (ShellPage.Home, "actionDanger", "clear"),
        })
        {
            if (transition.Target == ShellPage.Home) { await host.LoadGeneralAsync(workspace); }
            shell.Navigation.NavigateToPage(transition.Target);
            host.Render();
            Assert.True(navigate.IsEffectivelyVisible);
            navigationRoles = [.. navigate.Classes.Where(role => role is "actionPrimary" or "actionDanger")];
            Assert.Equal([transition.Role], navigationRoles);
            host.Capture($"button-roles-navigation-{transition.State}-{theme}");
            shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            Assert.Equal(transition.Target, shell.SelectedPage);
            Assert.True(shell.HexEditorWorkspace.HasDocument);
        }

        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.ApplyVersionSnapshot(CreateApprovedSettingsReferenceSnapshot());
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        host.Render();
        Button sourceEdit = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == shell.Settings.BeginEditUpdateSourceCommand);
        Size sourceHitSize = sourceEdit.Bounds.Size;
        _ = sourceEdit.Classes.Remove("inlineEdit");
        sourceEdit.Classes.Add("command");
        host.Render();
        Assert.Equal(sourceHitSize, sourceEdit.Bounds.Size);
        _ = sourceEdit.Classes.Remove("command");
        sourceEdit.Classes.Add("inlineEdit");
        host.Render();
        Avalonia.Controls.Shapes.Path sourceGlyph = Assert.Single(sourceEdit.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
        Assert.True(sourceGlyph.IsEffectivelyVisible && sourceGlyph.Bounds.Width > 0 && sourceGlyph.Bounds.Height > 0);
        Assert.True(Assert.IsType<ISolidColorBrush>(sourceGlyph.Stroke, exactMatch: false).Color.A > 0);
        foreach (bool destructive in new[] { false, true })
        {
            if (destructive)
            {
                shell.Settings.RequestDeleteVersionCommand.Execute(shell.Settings.VersionRows.First(row => row.CanDelete));
            }
            else
            {
                shell.Settings.RequestVersionPrimaryActionCommand.Execute(shell.Settings.VersionRows[0]);
            }
            host.Render();
            Button confirm = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
                button => button.Command == shell.Settings.ConfirmVersionActionCommand);
            Assert.True(confirm.IsEffectivelyVisible);
            string[] confirmRoles = [.. confirm.Classes.Where(role => role is "actionPrimary" or "actionDanger")];
            Assert.Equal([destructive ? "actionDanger" : "actionPrimary"], confirmRoles);
            if (destructive)
            {
                // Opening Settings applies the saved theme preference, so set the captured theme again.
                host.Window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
                host.Render();
                host.Capture($"button-roles-version-delete-{theme}");
            }
            shell.Settings.CancelVersionConfirmationCommand.Execute(null);
        }
    }

    /// <summary>File names on reveal buttons keep their underscores instead of losing them as access keys.</summary>
    [AvaloniaFact]
    public void FileRevealActionShowsUnderscoresInFileNames()
    {
        var reveal = new Button { Content = "dp_table.bin" };
        reveal.Classes.Add("fileRevealAction");
        reveal.Classes.Add("actionPrimary");
        var host = new Window { Content = reveal };
        host.Styles.Add(new StyleInclude(ProductionButtonStylesUri)
        {
            Source = ProductionButtonStylesUri,
        });
        host.Measure(new Size(188, 100));
        host.Arrange(new Rect(0, 0, 188, 100));

        ContentPresenter presenter = Assert.Single(
            reveal.GetVisualDescendants().OfType<ContentPresenter>(),
            candidate => candidate.TemplatedParent == reveal);
        // An AccessText child would hide the underscore, so the child must be a plain TextBlock.
        TextBlock name = Assert.IsType<TextBlock>(presenter.Child);
        Assert.Equal("dp_table.bin", name.Text);
    }

    /// <summary>Report-history rows use the shared command theme rather than the Fluent fallback template.</summary>
    [Fact]
    public void ReportHistoryEntryUsesOwnedSemanticCommandStyle()
    {
        var document = XDocument.Parse(
            ReadPresentationFile("Resources/MainWindowReportHistoryTemplates.axaml"));
        XElement entry = Assert.Single(document.Descendants(), element =>
            element.Name.LocalName == "Button" &&
            (string?)element.Attribute("Command") ==
            "{ReflectionBinding $parent[Window].DataContext.Reports.OpenReportHistoryEntryAsyncCommand}");
        string[] classes = ((string?)entry.Attribute("Classes") ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains("semanticAction", classes);
        Assert.Contains("command", classes);
    }

    /// <summary>Pointer activation has no persistent focus frame while keyboard focus remains explicitly visible.</summary>
    [Fact]
    public void SemanticButtonFocusUsesFocusVisibleWithoutAPlainFocusSelector()
    {
        AssertCoreButtonIncludes();
        string[] focusSelectors = [.. ReadPresentationXamlFiles().Select(XDocument.Parse)
            .SelectMany(document => document.Descendants())
            .Where(element => element.Name.LocalName == "Style")
            .Select(element => (string?)element.Attribute("Selector")).OfType<string>()
            .Where(selector => selector.Contains("Button", StringComparison.Ordinal) && selector.Contains(":focus", StringComparison.Ordinal))];
        Assert.NotEmpty(focusSelectors);
        Assert.All(focusSelectors, selector => Assert.Contains(":focus-visible", selector, StringComparison.Ordinal));
        Assert.Contains("NfcNavFocusRingShadow", ExtractStyle(ReadPresentationFile("Styles/MainWindowButtonStyles.axaml"), "RadioButton.activityFilter"), StringComparison.Ordinal);
    }
}
