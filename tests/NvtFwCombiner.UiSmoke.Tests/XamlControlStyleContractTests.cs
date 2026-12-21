using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Focus;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.Behaviors;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Regression coverage for shared Avalonia visual-control contracts.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed partial class XamlControlStyleContractTests
{
    private static readonly Regex ThemeTokenDefinitionPattern = ThemeTokenDefinitionRegex();

    private static readonly Regex ThemeShadowTokenDefinitionPattern = ThemeShadowTokenDefinitionRegex();

    private static readonly Regex ThemeCornerRadiusTokenDefinitionPattern = ThemeCornerRadiusTokenDefinitionRegex();

    private static readonly Regex ThemeSpacingTokenDefinitionPattern = ThemeSpacingTokenDefinitionRegex();

    private static readonly Regex ThemeFontSizeTokenDefinitionPattern = ThemeFontSizeTokenDefinitionRegex();

    private static readonly Regex ThemeFontFamilyTokenDefinitionPattern = ThemeFontFamilyTokenDefinitionRegex();

    private static readonly Regex DynamicThemeReferencePattern = DynamicThemeReferenceRegex();

    private static readonly Regex ColorLiteralPattern = ColorLiteralRegex();

    private static readonly Regex RawCommonSpacingPattern = RawCommonSpacingRegex();

    private static readonly Regex RawCommonFontSizePattern = RawCommonFontSizeRegex();

    /// <summary>Literal hexadecimal glyphs reach production text, editable presenters and separate top-level roots.</summary>
    [AvaloniaFact]
    public async Task HexFontFeaturesReachMainWindowToolTipAndEditableText()
    {
        using var workspace = TempWorkspace.Create("hex-font-features");
        PresentationHostServices services = await ReportControlTestHost.CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await ReportControlTestHost.AwaitHistoryReadyAsync(window);
            MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
            shell.BeginGeneralMergeFromHomeCommand.Execute(null);
            shell.WorkflowSession.WorkflowContextSetup.SelectedIc = "NT51929";
            shell.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);
            shell.Merge.GeneralMergeOutputLength = "0x100";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            FontFeatureCollection expected = FontFeatureCollection.Parse("-calt,-liga");
            TextBlock label = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Classes.Contains("fieldLabel") &&
                    text.Text == shell.Text.OutputLengthLabel);
            Assert.Equal(expected, label.FontFeatures);

            TextBox editor = Assert.Single(window.GetVisualDescendants().OfType<TextBox>(),
                text => text.IsEffectivelyVisible &&
                    Avalonia.Automation.AutomationProperties.GetName(text) == shell.Text.OutputLengthLabel);
            Assert.False(editor.IsReadOnly);
            Assert.Equal("0x100", editor.Text);
            Assert.Equal(expected, editor.FontFeatures);
            TextPresenter presenter = Assert.Single(editor.GetVisualDescendants().OfType<TextPresenter>());
            Assert.Equal(expected, presenter.FontFeatures);

            // Headless hosts popups in the window overlay, so a PopupRoot cannot be created here.
            // A second top level, unrelated to the main window, proves the application style
            // reaches separate roots. PopupRoot is such a top level on the desktop.
            var separateText = new TextBlock { Text = "0x100" };
            var separateRoot = new Window { Content = separateText };
            separateRoot.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(expected, TextElement.GetFontFeatures(separateRoot));
                Assert.Equal(expected, separateText.FontFeatures);
            }
            finally
            {
                separateRoot.Close();
            }
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }

    /// <summary>Setup is a separate application, so it declares the same hexadecimal glyph style.</summary>
    [Theory]
    [InlineData("NvtFwCombiner.Presentation.Avalonia")]
    [InlineData("NvtFwCombiner.DistributionLauncher")]
    public void EveryDesktopApplicationTurnsOffHexadecimalLigatures(string project)
    {
        var application = XDocument.Load(RepositoryPaths.FromRepositoryRoot("src", project, "App.axaml"));
        XElement style = Assert.Single(application.Descendants(),
            element => element.Name.LocalName == "Style" && (string?)element.Attribute("Selector") == ":is(TopLevel)");
        XElement setter = Assert.Single(style.Elements(),
            element => (string?)element.Attribute("Property") == "TextElement.FontFeatures");
        Assert.Equal("-calt,-liga", (string?)setter.Attribute("Value"));
    }

    /// <summary>Keeps every technical hexadecimal field on one canonical display format.</summary>
    [AvaloniaFact]
    public void HexInputBehaviorNormalizesAddressesBytesAndExcelPaste()
    {
        Assert.True(Avalonia.Threading.Dispatcher.UIThread.CheckAccess());
        Assert.Equal("0xAB12", NormalizeHexText("0Xab12g", HexTextInputMode.Address));
        Assert.Equal("0x123A", NormalizeHexText("123a", HexTextInputMode.Address));
        Assert.Equal("C5", NormalizeHexText("c5z", HexTextInputMode.Byte));
        Assert.Equal(
            "A5\t5A\r\n01,FF",
            NormalizeHexText("a5\t5a\r\n01,ffz", HexTextInputMode.ByteSequence));
    }

    private static string NormalizeHexText(string text, HexTextInputMode mode)
    {
        var textBox = new TextBox { Text = text, CaretIndex = text.Length };
        HexTextInputBehavior.SetMode(textBox, mode);
        string normalized = textBox.Text;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(normalized, textBox.Text);
        return textBox.Text;
    }

    /// <summary>Ensures badge alignment and raw-text scrolling remain centralized.</summary>
    [Fact]
    public void SharedControlStylesDefineTheBadgeAndReadOnlyRawContracts()
    {
        string controlStyles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml");
        string windowStyles = ReadPresentationFile("Styles/MainWindowStyles.axaml");
        string compactBadge = ExtractStyle(controlStyles, "Label.compactBadge");
        string neutralBadge = ExtractStyle(controlStyles, "Label.neutralBadge");
        string reportBadge = ExtractStyle(controlStyles, "Label.reportBadge");
        string countBadge = ExtractStyle(controlStyles, "Label.countBadge");
        string technicalInput = ExtractStyle(windowStyles, "TextBox.technicalCenteredInput");
        string addressInput = ExtractStyle(windowStyles, "TextBox.addressInput");
        string hexByteInput = ExtractStyle(windowStyles, "TextBox.hexByteInput");

        Assert.Contains("HorizontalContentAlignment\" Value=\"Center\"", compactBadge, StringComparison.Ordinal);
        Assert.Contains("VerticalContentAlignment\" Value=\"Center\"", compactBadge, StringComparison.Ordinal);
        Assert.Contains("MinHeight\" Value=\"22\"", compactBadge, StringComparison.Ordinal);
        Assert.Contains("NfcSurfaceSubtleBrush", neutralBadge, StringComparison.Ordinal);
        Assert.DoesNotContain("MinHeight", reportBadge, StringComparison.Ordinal);
        Assert.DoesNotContain("MinHeight", countBadge, StringComparison.Ordinal);
        Assert.Contains("NfcTechnicalFontFamily", technicalInput, StringComparison.Ordinal);
        Assert.DoesNotContain("FontFamily", addressInput, StringComparison.Ordinal);
        Assert.DoesNotContain("FontFamily", hexByteInput, StringComparison.Ordinal);
        Assert.Contains("Selector=\"TextBox.readOnlyRaw\"", controlStyles, StringComparison.Ordinal);
        Assert.Contains("IsReadOnly\" Value=\"True\"", controlStyles, StringComparison.Ordinal);
        Assert.Contains("ScrollViewer.HorizontalScrollBarVisibility\" Value=\"Auto\"", controlStyles, StringComparison.Ordinal);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"", controlStyles, StringComparison.Ordinal);
    }

    /// <summary>Ensures application resources expose the shared control style library to all views.</summary>
    [Fact]
    public void SharedControlStyleLibraryIsIncludedByTheApplication()
    {
        string application = ReadPresentationFile("App.axaml");
        string slotCard = ReadPresentationFile("Views/FirmwareSlotCard.axaml");

        Assert.Contains("Styles/MainWindowControlStyles.axaml", application, StringComparison.Ordinal);
        Assert.DoesNotContain("Styles/MessageCenterStyles.axaml", application, StringComparison.Ordinal);
        Assert.Contains("Styles/MessageCenterStyles.axaml", ReadPresentationFile("Views/MessageCenterModal.axaml"), StringComparison.Ordinal);
        Assert.DoesNotContain("Styles/SettingsVersionStyles.axaml", application, StringComparison.Ordinal);
        Assert.Contains("Styles/SettingsVersionStyles.axaml", ReadPresentationFile("Views/SettingsModal.axaml"), StringComparison.Ordinal);
        Assert.Contains("<Label", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes=\"compactBadge slotBadge firmwareSlotRequirement availableInput\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding Display.IsGuidanceVisible, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("ToolTip.Placement=\"BottomEdgeAlignedLeft\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("ToolTip.VerticalOffset=\"8\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("ToolTip.BetweenShowDelay=\"-1\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("ToolTip.Tip=\"{Binding Display.DisplayDetail, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Classes=\"fileRevealAction\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Command=\"{ReflectionBinding $parent[Window].DataContext.RevealFileCommand}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Display.DisplayNameWithSelectionContext, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        XElement filename = Assert.Single(XDocument.Parse(slotCard).Descendants(),
            element => element.Name.LocalName == "TextBlock" &&
                (string?)element.Attribute("Text") == "{Binding Display.DisplayNameWithSelectionContext, ElementName=Root}");
        Assert.Equal("Wrap", (string?)filename.Attribute("TextWrapping"));
        Assert.Null(filename.Attribute("TextTrimming"));
        Assert.Equal("{Binding Display.DisplayDetail, ElementName=Root}", (string?)filename.Parent!.Attributes()
            .Single(attribute => attribute.Name.LocalName == "ToolTip.Tip").Value);
        Assert.Contains("IsVisible=\"{Binding Display.HasFile, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
        Assert.Contains("CommandParameter=\"{Binding Display.FilePath, ElementName=Root}\"", slotCard, StringComparison.Ordinal);
    }

    /// <summary>The full-path hover card stays offset from the filename and leaves its routed click intact.</summary>
    [AvaloniaFact]
    public void FileRevealHoverCardShowsTheAbsolutePathWithoutCompetingForThePointer()
    {
        const string selectedPath = @"C:\firmware\selected source.bin";
        Assert.Contains(
            "ToolTip.Tip=\"{Binding Display.DisplayDetail, ElementName=Root}\"",
            ReadPresentationFile("Views/FirmwareSlotCard.axaml"),
            StringComparison.Ordinal);
        (Control View, object Context)[] cases =
        [
            (
                new FirmwareSlotCard(),
                new FirmwareSlotViewModel("base", "Base firmware", "Complete firmware", FirmwareSlotKind.Base)
                {
                    FilePath = selectedPath,
                }),
            (
                new FirmwareSlotCard(),
                new GeneralMergeMappingViewModel("source-1", 1, ShellTextResources.For(ShellLanguage.English))
                {
                    FilePath = selectedPath,
                }),
        ];
        foreach ((Control view, object context) in cases)
        {
            view.DataContext = context;
            view.Measure(new Size(1600, 900));
            view.Arrange(new Rect(view.DesiredSize));
            Button fileButton = Assert.Single(
                view.GetLogicalDescendants().OfType<Button>(),
                button => button.Classes.Contains("fileRevealAction"));
            string pathText = context switch
            {
                FirmwareSlotViewModel slot => slot.DisplayDetail,
                GeneralMappingRowViewModel mapping => mapping.DisplayDetail,
                _ => throw new InvalidOperationException("Unknown file reveal context."),
            };

            Assert.Equal(selectedPath, pathText);
            Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, ToolTip.GetPlacement(fileButton));
            Assert.Equal(8, ToolTip.GetVerticalOffset(fileButton));
            Assert.Equal(-1, ToolTip.GetBetweenShowDelay(fileButton));
            ToolTip.SetTip(fileButton, pathText);

            bool clicked = false;
            fileButton.Click += (_, _) => clicked = true;
            ToolTip.SetIsOpen(fileButton, true);

            Assert.True(ToolTip.GetIsOpen(fileButton));
            fileButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(clicked);

            ToolTip.SetIsOpen(fileButton, false);
        }
    }

    /// <summary>The IC detail tooltip supports pointer and keyboard discovery without becoming interactive.</summary>
    [AvaloniaFact]
    public void IcDetailTooltipUsesOneNonInteractiveFocusAwareCard()
    {
        string shellPanels = ReadPresentationFile("Resources/MainWindowShellPanels.axaml");
        var document = XDocument.Parse(shellPanels);
        XElement combo = Assert.Single(
            document.Descendants(),
            element =>
                element.Name.LocalName == "ComboBox" &&
                (string?)element.Attribute("ItemsSource") == "{Binding WorkflowSession.IcChoices}");
        XElement tipProperty = Assert.Single(
            combo.Elements(),
            element => element.Name.LocalName == "ToolTip.Tip");
        XElement toolTip = Assert.Single(
            tipProperty.Elements(),
            element => element.Name.LocalName == "ToolTip");

        Assert.Equal("True", combo.Attributes().Single(attribute => attribute.Name.LocalName == "FocusToolTipBehavior.IsEnabled").Value);
        Assert.Equal("{Binding WorkflowSession.SelectedIcDetailAutomationText}", combo.Attributes().Single(attribute => attribute.Name.LocalName == "AutomationProperties.HelpText").Value);
        Assert.Equal("False", (string?)toolTip.Attribute("IsHitTestVisible"));
        XElement detailCard = Assert.Single(
            toolTip.Descendants(),
            element => (string?)element.Attribute("Classes") == "icDetailCard");
        Assert.Equal(
            4,
            detailCard.Descendants().Count(element =>
                element.Name.LocalName == "Path" &&
                ((string?)element.Attribute("Classes"))?.StartsWith("icDetail", StringComparison.Ordinal) == true));
        Assert.DoesNotContain(
            detailCard.Descendants(),
            element => (string?)element.Attribute("Text") is "{Binding WorkflowSession.SelectedIcDetailReuse}" or "{Binding WorkflowSession.SelectedIcDetailSupport}");

        var control = new ComboBox
        {
            ItemsSource = new[] { "NT51929", "NT51932" },
            SelectedIndex = 0,
        };
        ToolTip.SetTip(control, new ToolTip { IsHitTestVisible = false });
        FocusToolTipBehavior.SetIsEnabled(control, true);
        Assert.True(FocusToolTipBehavior.GetIsEnabled(control));
        Assert.False(Assert.IsType<ToolTip>(ToolTip.GetTip(control)).IsHitTestVisible);

        ToolTip.SetIsOpen(control, true);
        control.SelectedIndex = 1;
        Assert.False(ToolTip.GetIsOpen(control));
        Assert.False(ToolTip.GetServiceEnabled(control));

        control.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent)
        {
            NavigationMethod = NavigationMethod.Unspecified,
        });
        Assert.False(ToolTip.GetIsOpen(control));

        control.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        Assert.True(ToolTip.GetServiceEnabled(control));
        control.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent)
        {
            NavigationMethod = NavigationMethod.Unspecified,
        });
        Assert.False(ToolTip.GetIsOpen(control));
        control.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        control.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent)
        {
            NavigationMethod = NavigationMethod.Tab,
        });
        Assert.True(ToolTip.GetIsOpen(control));
    }

    /// <summary>Maintains the compact Utility card hierarchy while keeping the full raw-editor warning on hover.</summary>
    [Fact]
    public void HomeUtilityCardUsesOneLineSummaryAndHoverDetail()
    {
        string homeTemplates = ReadPresentationFile("Resources/MainWindowPageTemplates.axaml");
        string visualStyles = ReadPresentationFile("Styles/MainWindowVisualStyles.axaml");
        string openPill = ExtractStyle(visualStyles, "Border.workflowOpenPill");
        string openText = ExtractStyle(visualStyles, "Border.workflowOpenPill TextBlock");
        string hoverPill = ExtractStyle(
            visualStyles,
            "Button.command:pointerover Border.workflowOpenPill");
        string hoverText = ExtractStyle(
            visualStyles,
            "Button.command:pointerover Border.workflowOpenPill TextBlock");
        string pressedPill = ExtractStyle(
            visualStyles,
            "Button.command:pressed Border.workflowOpenPill");
        string pressedText = ExtractStyle(
            visualStyles,
            "Button.command:pressed Border.workflowOpenPill TextBlock");

        Assert.Contains("Text=\"{Binding Text.UtilToolsLabel}\"", homeTemplates, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Text.UtilToolsHomeTitle}\"", homeTemplates, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Text.UtilToolsHomeDetail}\"", homeTemplates, StringComparison.Ordinal);
        Assert.Contains("TextTrimming=\"CharacterEllipsis\"", homeTemplates, StringComparison.Ordinal);
        Assert.Contains("ToolTip.Tip=\"{Binding Text.HexEditorDetail}\"", homeTemplates, StringComparison.Ordinal);
        Assert.Contains("Background\" Value=\"{DynamicResource NfcAccentSurfaceBrush}", openPill, StringComparison.Ordinal);
        Assert.Contains("BorderBrush\" Value=\"{DynamicResource NfcAccentBorderLightBrush}", openPill, StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush", openText, StringComparison.Ordinal);
        Assert.Contains("Background\" Value=\"{DynamicResource NfcAccentBrush}", hoverPill, StringComparison.Ordinal);
        Assert.Contains("BorderBrush\" Value=\"{DynamicResource NfcAccentBrush}", hoverPill, StringComparison.Ordinal);
        Assert.Contains("NfcSurfaceBrush", hoverText, StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush", pressedPill, StringComparison.Ordinal);
        Assert.Contains("NfcSurfaceBrush", pressedText, StringComparison.Ordinal);
    }

    /// <summary>Keeps bounded multi-byte insertion explicit, accessible, and separate from overwrite/fill mode.</summary>
    [Fact]
    public void HexEditorBatchInsertUsesAContextActionAndBoundedModal()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string insertModal = ReadPresentationFile("Views/HexEditorInsertBytesModal.axaml");

        Assert.Contains("<views:HexEditorInsertBytesModal", shell, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding IsInsertBytesPromptOpen}\"", shell, StringComparison.Ordinal);
        Assert.Contains("<NumericUpDown", insertModal, StringComparison.Ordinal);
        Assert.Contains("Maximum=\"{Binding MaximumInsertByteCount}\"", insertModal, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding ConfirmInsertBytesCommand}\"", insertModal, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding CancelInsertBytesCommand}\"", insertModal, StringComparison.Ordinal);
    }

    /// <summary>Keeps CtrlRAM version confirmation in a typed UI contract without firmware layout details.</summary>
    [Fact]
    public void BuildSettingsUsesTypedCtrlRamPreserveOrEditChoice()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string modal = ReadPresentationFile("Views/OutputDeliveryConfirmationModal.axaml");
        string styles = ReadPresentationFile("Styles/MainWindowStyles.axaml");

        Assert.Contains("<views:OutputDeliveryConfirmationModal", shell, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding OutputDelivery.IsOpen}\"", shell, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding HasCtrlRamOptions}\"", modal, StringComparison.Ordinal);
        Assert.Contains("SelectCtrlRamFirmwareVersionPreserveCommand", modal, StringComparison.Ordinal);
        Assert.Contains("SelectCtrlRamFirmwareVersionEditCommand", modal, StringComparison.Ordinal);
        // Standard has one preserve/edit pair; the AB editor template has its own pair. Fill byte uses the inline pen edit.
        Assert.Equal(4, modal.Split("Classes=\"segment versionChoice\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("Command=\"{Binding PreserveCommand}\"", modal, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding EditCommand}\"", modal, StringComparison.Ordinal);
        Assert.Contains("CtrlRamOptions.Text.CtrlRamFirmwareVersionKeepLabel", modal, StringComparison.Ordinal);
        Assert.Contains("CtrlRamOptions.Text.CtrlRamFirmwareVersionEditLabel", modal, StringComparison.Ordinal);
        Assert.Contains("TryCreateCtrlRamFirmwareVersionEdit", ReadPresentationFile("ViewModels/ReplacePresentationViewModel.Execution.cs"), StringComparison.Ordinal);
        Assert.Contains("CtrlRamOptions.Text.CtrlRamFirmwareVersionByteLabel", modal, StringComparison.Ordinal);
        Assert.Contains("CtrlRamOptions.Text.CtrlRamFirmwareSubVersionByteLabel", modal, StringComparison.Ordinal);
        Assert.Contains("Selector=\"TextBox.hexByteInput\"", styles, StringComparison.Ordinal);
        Assert.Contains("Selector=\"ToggleButton.versionChoice\"", styles, StringComparison.Ordinal);
        Assert.Contains("Classes=\"technicalCenteredInput hexByteInput\"", modal, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CtrlRamBaseVersionValue\" Classes=\"versionValue\"", modal, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CtrlRamVersionModeRow\"", modal, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CtrlRamVersionFieldRow\"", modal, StringComparison.Ordinal);
        Assert.DoesNotContain("Classes=\"versionSummaryCard\"", modal, StringComparison.Ordinal);
        Assert.Contains("behaviors:HexTextInputBehavior.Mode\" Value=\"ByteSequence\"", styles, StringComparison.Ordinal);
        Assert.DoesNotContain("FirmwareConfigLayout", modal, StringComparison.Ordinal);
        Assert.DoesNotContain("Combiner.exe", modal, StringComparison.Ordinal);
        Assert.DoesNotContain("0x", modal, StringComparison.Ordinal);
    }

    /// <summary>Every composition run exposes typed steps plus a reduced-motion-safe activity indicator.</summary>
    [Fact]
    public void CompositionRunShowsGlobalWorkflowProgress()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string contextPanel = ReadPresentationFile("Resources/MainWindowShellPanels.axaml");
        string styles = ReadPresentationFile("Styles/MainWindowStyles.axaml");
        string nodeStyle = ExtractStyle(styles, "Border.runProgressNode");
        string activeNodeStyle = ExtractStyle(styles, "Border.runProgressNode.active");
        string markerStyle = ExtractStyle(styles, "TextBlock.runProgressMarker");
        var contextDocument = XDocument.Parse(contextPanel);
        XElement progressBar = Assert.Single(
            contextDocument.Descendants(),
            static element => element.Name.LocalName == "ProgressBar");

        XElement shellProgress = Assert.Single(
            XDocument.Parse(shell).Descendants(),
            static element => element.Name.LocalName == "ProgressBar");
        Assert.Equal("{ReflectionBinding Progress}", shellProgress.Attribute("Value")?.Value);
        Assert.Contains("IsVisible=\"{Binding RunSession.IsRunInProgress}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{Binding RunSession.CompositionProgress.Steps}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"{Binding AccessibleLabel}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding StateMarker}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("Classes=\"runProgressMarker\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.AccessibilityView=\"Raw\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding RunSession.ActiveRunIc}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding RunSession.ActiveRunNumber}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding RunSession.IsRunInProgress}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding RunSession.ActiveRunContextLabel}\"", contextPanel, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding WorkflowSession.IsDeviceContextSelectionVisible}\"", contextPanel, StringComparison.Ordinal);
        Assert.Equal("True", progressBar.Attribute("IsIndeterminate")?.Value);
        Assert.Equal("{Binding RunSession.ShouldAnimateRunProgress}", progressBar.Attribute("IsVisible")?.Value);
        Assert.Equal(
            "{Binding RunSession.RunProgressStatusLabel}",
            progressBar.Attribute("AutomationProperties.Name")?.Value);
        Assert.Contains("Property=\"Height\" Value=\"22\"", nodeStyle, StringComparison.Ordinal);
        Assert.Contains("Property=\"BorderThickness\" Value=\"2\"", nodeStyle, StringComparison.Ordinal);
        Assert.Contains("Property=\"BorderThickness\" Value=\"2\"", activeNodeStyle, StringComparison.Ordinal);
        Assert.Contains("NfcTextStrongBrush", markerStyle, StringComparison.Ordinal);
        Assert.DoesNotContain("AutomationProperties.Name=\"{Binding DeviceContextStatus}\"", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("Value=\"{Binding RunProgress", contextPanel, StringComparison.Ordinal);
    }

    /// <summary>Ensures the desktop shell and distributed executable use the dedicated compact app icon.</summary>
    [Fact]
    public void PresentationUsesTheDedicatedApplicationIcon()
    {
        string shell = ReadPresentationFile("MainWindow.axaml");
        string project = ReadPresentationFile("NvtFwCombiner.Presentation.Avalonia.csproj");
        string icon = RepositoryPaths.FromRepositoryRoot(
            "src",
            "NvtFwCombiner.Presentation.Avalonia",
            "Assets",
            "AppIcon.ico");

        Assert.Contains("Icon=\"/Assets/AppIcon.ico\"", shell, StringComparison.Ordinal);
        Assert.Contains("<ApplicationIcon>Assets\\AppIcon.ico</ApplicationIcon>", project, StringComparison.Ordinal);
        Assert.True(File.Exists(icon));
        Assert.NotEqual(0, new FileInfo(icon).Length);
    }

    /// <summary>Ensures startup never loads a repository fixture without an explicit launch option.</summary>
    [Fact]
    public void PresentationStartupHasNoImplicitDebugFixtureLoading()
    {
        string startup = ReadPresentationFile("MainWindow.Report.cs");
        string window = ReadPresentationFile("MainWindow.axaml.cs");
        string presentation = RepositoryPaths.FromRepositoryRoot(
            "src",
            "NvtFwCombiner.Presentation.Avalonia");

        Assert.False(File.Exists(Path.Combine(presentation, "DebugDemoFixture.cs")));
        Assert.False(File.Exists(Path.Combine(presentation, "MainWindow.DebugDemo.cs")));
        Assert.DoesNotContain("ApplyDebugDemoWhenNoLaunchOptions", startup, StringComparison.Ordinal);
        Assert.DoesNotContain("#if DEBUG", startup, StringComparison.Ordinal);
        Assert.DoesNotContain("ReportHistoryFileStore.LoadInto(viewModel);", window, StringComparison.Ordinal);
        Assert.Contains("_preloadSession.RunOptionalStagesAsync(", window, StringComparison.Ordinal);
        Assert.Contains("ReportHistoryFileStore.LoadAsync", window, StringComparison.Ordinal);
        Assert.Contains("ApplyStartupReportAsync(", startup, StringComparison.Ordinal);
    }

    /// <summary>Prevents repeated shell, panel, row, and text property bundles from drifting back into templates.</summary>
    [Fact]
    public void SharedControlStylesOwnTheCommonXamlRoles()
    {
        var pages = XDocument.Parse(ReadPresentationFile("Resources/MainWindowPageTemplates.axaml"));
        XElement[] settingsNavigationItems =
        [
            .. pages.Descendants().Where(element =>
                element.Name.LocalName == "RadioButton" &&
                ((string?)element.Attribute("Classes"))?.Split(' ').Contains("settingsNavItem") == true),
        ];
        Assert.Equal(6, settingsNavigationItems.Length);
        Assert.All(
            settingsNavigationItems,
            static item => Assert.Equal("SettingsSections", (string?)item.Attribute("GroupName")));
        Assert.Equal(
            [
                "{Binding Settings.IsOverviewSelected, Mode=OneWay}",
                "{Binding Settings.IsPreferencesSelected, Mode=OneWay}",
                "{Binding Settings.IsConfigSelected, Mode=OneWay}",
                "{Binding Settings.IsScriptSectionSelected, Mode=OneWay}",
                "{Binding Settings.IsVersionSelected, Mode=OneWay}",
                "{Binding Settings.IsSupportMatrixOpen, Mode=OneWay}",
            ],
            settingsNavigationItems.Select(static item => (string?)item.Attribute("IsChecked")));
        Assert.True(typeof(ISelectionItemProvider).IsAssignableFrom(typeof(RadioButtonAutomationPeer)));

        string styles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml");
        foreach (string selector in new[]
        {
            "Border.shellBar",
            "Border.homePreviewSurface",
            "Border.roomyPanel",
            "Border.contentPanel",
            "Border.listRow",
            "Border.settingRow",
            "Border.settingsNavigationSurface",
            "Border.settingsOptionRow",
            "TextBlock.panelTitle",
            "TextBlock.compactTitle",
            "TextBlock.supportingText",
            "TextBlock.infoText",
            "TextBlock.technicalValue",
        })
        {
            _ = ExtractStyle(styles, selector);
        }

        string buttonStyles = ReadPresentationFile("Styles/MainWindowButtonStyles.axaml");
        foreach (string selector in new[]
        {
            "Button.settingsNavItem",
            "Button.settingsNavItem:pointerover /template/ ContentPresenter#PART_ContentPresenter",
            "Button.settingsNavItem.selected /template/ ContentPresenter#PART_ContentPresenter",
            "Button.settingsNavItem:focus-visible /template/ ContentPresenter#PART_ContentPresenter",
        })
        {
            _ = ExtractStyle(buttonStyles, selector);
        }

        string[] legacyPropertyBundles =
        [
            "FontSize=\"13\" FontWeight=\"SemiBold\" Foreground=\"#0F172A\"",
            "FontSize=\"12\" Foreground=\"#64748B\"",
            "FontSize=\"11\" Foreground=\"#64748B\"",
            "FontSize=\"10\" FontWeight=\"SemiBold\" Foreground=\"#64748B\"",
            "FontFamily=\"Cascadia Mono, Consolas\" FontSize=\"12\" Foreground=\"#0F172A\"",
        ];

        foreach (string xaml in ReadPresentationXamlFiles())
        {
            foreach (string bundle in legacyPropertyBundles)
            {
                Assert.DoesNotContain(bundle, xaml, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("CornerRadius=\"999\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Property=\"CornerRadius\" Value=\"999\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("CornerRadius=\"8\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Property=\"CornerRadius\" Value=\"8\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("CornerRadius=\"6\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Property=\"CornerRadius\" Value=\"6\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("compactStrongText", xaml, StringComparison.Ordinal);
        }
    }

    /// <summary>Reads a presentation source file relative to the repository root.</summary>
    internal static string ReadPresentationFile(string relativePath)
    {
        return File.ReadAllText(
            RepositoryPaths.FromRepositoryRoot("src", "NvtFwCombiner.Presentation.Avalonia", relativePath));
    }

    private static IEnumerable<string> ReadPresentationXamlFiles()
    {
        string presentationRoot = RepositoryPaths.FromRepositoryRoot("src", "NvtFwCombiner.Presentation.Avalonia");
        return Directory.EnumerateFiles(presentationRoot, "*.axaml", SearchOption.AllDirectories)
            .Select(File.ReadAllText);
    }

    internal static Match[] ReadThemeTokenDefinitions()
    {
        return [.. ThemeTokenDefinitionPattern.Matches(ReadPresentationFile("Styles/ThemeTokens.axaml")).Cast<Match>()];
    }

    internal static Match[] ReadThemeShadowTokenDefinitions()
    {
        return [.. ThemeShadowTokenDefinitionPattern.Matches(ReadPresentationFile("Styles/ThemeTokens.axaml")).Cast<Match>()];
    }

    internal static Match[] ReadThemeCornerRadiusTokenDefinitions()
    {
        return [.. ThemeCornerRadiusTokenDefinitionPattern
            .Matches(ReadPresentationFile("Styles/ThemeTokens.axaml"))
            .Cast<Match>()];
    }

    internal static Match[] ReadThemeFontFamilyTokenDefinitions()
    {
        return [.. ThemeFontFamilyTokenDefinitionPattern
            .Matches(ReadPresentationFile("Styles/ThemeTokens.axaml"))
            .Cast<Match>()];
    }

    internal static Match[] ReadThemeSpacingTokenDefinitions()
    {
        return [.. ThemeSpacingTokenDefinitionPattern
            .Matches(ReadPresentationFile("Styles/ThemeTokens.axaml"))
            .Cast<Match>()];
    }

    internal static Match[] ReadThemeFontSizeTokenDefinitions()
    {
        return [.. ThemeFontSizeTokenDefinitionPattern
            .Matches(ReadPresentationFile("Styles/ThemeTokens.axaml"))
            .Cast<Match>()];
    }

    [GeneratedRegex("<SolidColorBrush\\s+x:Key=\"(?<key>Nfc[A-Za-z]+)\"\\s+Color=\"(?<color>#[0-9A-Fa-f]{6,8})\"\\s*/>", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeTokenDefinitionRegex();

    [GeneratedRegex("<BoxShadows\\s+x:Key=\"(?<key>Nfc[A-Za-z]+)\">[^<]+</BoxShadows>", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeShadowTokenDefinitionRegex();

    [GeneratedRegex("<CornerRadius\\s+x:Key=\"(?<key>Nfc[A-Za-z]+)\">[^<]+</CornerRadius>", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeCornerRadiusTokenDefinitionRegex();

    [GeneratedRegex("<x:Double\\s+x:Key=\"(?<key>Nfc(?:Space[0-9]+|FieldSpacing|WorkflowGroupSpacing|WorkspaceColumnSpacing))\">(?<value>[^<]+)</x:Double>", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeSpacingTokenDefinitionRegex();

    [GeneratedRegex("<x:Double\\s+x:Key=\"(?<key>NfcFontSize[0-9]+)\">(?<value>[^<]+)</x:Double>", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeFontSizeTokenDefinitionRegex();

    [GeneratedRegex("<FontFamily\\s+x:Key=\"(?<key>Nfc[A-Za-z]+)\">(?<value>[^<]+)</FontFamily>", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeFontFamilyTokenDefinitionRegex();

    [GeneratedRegex("\\{DynamicResource\\s+(?<key>Nfc[A-Za-z0-9]+)\\}", RegexOptions.CultureInvariant)]
    private static partial Regex DynamicThemeReferenceRegex();

    [GeneratedRegex("#[0-9A-Fa-f]{3,8}", RegexOptions.CultureInvariant)]
    private static partial Regex ColorLiteralRegex();

    [GeneratedRegex("\\b(?:Row|Column)?Spacing=\"(?:2|4|8|12|16)\"", RegexOptions.CultureInvariant)]
    private static partial Regex RawCommonSpacingRegex();

    [GeneratedRegex("(?:\\bFontSize=\"(?:10|11|12|13|14)\"|Property=\"FontSize\"\\s+Value=\"(?:10|11|12|13|14)\")", RegexOptions.CultureInvariant)]
    private static partial Regex RawCommonFontSizeRegex();
}
