using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

internal sealed class IcEditorTestHost : IDisposable
{
    private IcEditorTestHost(FakeIcFileStateSession session, IcEditorProbe editor, bool dark, bool chinese)
    {
        Session = session;
        Port = editor;
        StatePort = new IcEditorSessionProbe(session);
        Model = new IcFileEditorViewModel(StatePort, editor, new IcEditorText(chinese));
        Modal = new IcFileEditorModal { DataContext = Model };
        Window = new Window
        {
            Width = 1280,
            Height = 800,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = Modal,
        };
        foreach (string file in new[] { "MainWindowStyles.axaml", "MainWindowButtonStyles.axaml", "MainWindowVisualStyles.axaml" })
        {
            var source = new Uri($"avares://NvtFwCombiner.Presentation.Avalonia/Styles/{file}");
            Window.Styles.Add(new StyleInclude(source) { Source = source });
        }
        Window.Show();
        Model.OpenCommand.Execute(null);
        Layout();
    }

    internal FakeIcFileStateSession Session { get; }
    internal IcEditorSessionProbe StatePort { get; }
    internal IcEditorProbe Port { get; }
    internal IcFileEditorViewModel Model { get; }
    internal IcFileEditorModal Modal { get; }
    internal Window Window { get; }

    internal static async Task<IcEditorTestHost> CreateAsync(bool dark = false, bool chinese = false,
        bool longList = false, bool tree = false)
    {
        var session = new FakeIcFileStateSession(longList ? UiPortSample.LongList : UiPortSample.Normal);
        session.QueueReload(session.Current with
        {
            Files = [new IcFileState("demo", "ic/demo.yaml", IcFileOrigin.BuiltIn, []), .. session.Current.Files.Skip(1)],
        });
        _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
        var editor = new IcEditorProbe(new FakeIcFileEditor(longList || tree ? UiPortSample.LongList : UiPortSample.Normal), tree);
        return new IcEditorTestHost(session, editor, dark, chinese);
    }

    internal async Task OpenAsync()
    {
        Modal.FindControl<ListBox>("FileList")!.SelectedIndex = 0;
        await Model.SelectFileAsync("demo");
        Layout();
    }

    internal Control Field(string id)
    {
        return Assert.Single(Modal.GetVisualDescendants().OfType<IcEditorFieldControl>(),
            control => control.DataContext is IcEditorField field && field.Id == id).Editor!;
    }

    internal async Task EditAsync(string value = "2000", string reason = "Update size")
    {
        if (Field("size-0") is ComboBox choice)
        {
            choice.SelectedIndex = value == "2000" ? 1 : 0;
        }
        else
        {
            Assert.IsType<TextBox>(Field("size-0")).Text = value;
        }
        Modal.FindControl<TextBox>("ReasonBox")!.Text = reason;
        await Model.PendingValidation;
        Layout();
    }

    internal void Click(Button button)
    {
        Point point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), Window)!.Value;
        Window.MouseMove(point, RawInputModifiers.None);
        Window.MouseDown(point, MouseButton.Left);
        Window.MouseUp(point, MouseButton.Left);
        Layout();
    }

    internal void Escape()
    {
        Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Layout();
    }

    internal void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        Window.Close();
    }
}

internal sealed class IcEditorProbe(FakeIcFileEditor inner, bool tree = false) : IIcFileEditor
{
    internal IcFileEditResult? WriteResult { get; set; }
    internal IcFileEditResult? OpenResult { get; set; }
    internal IcFileEditResult? ValidationResult { get; set; }
    internal ImmutableArray<IcFileEdit> SavedEdits { get; private set; } = [];
    internal int RestoreFiles { get; private set; }
    internal Func<IcFileEditDocument, IcFileEditDocument>? DocumentProjection { get; set; }
    internal Func<CancellationToken, Task<IcFileEditResult>>? ValidationHandler { get; set; }
    internal List<string> RestoredFields { get; } = [];

    public async ValueTask<IcFileEditResult> OpenAsync(string icId, CancellationToken cancellationToken)
    {
        return OpenResult ?? Project(await inner.OpenAsync(icId, cancellationToken));
    }

    public ValueTask<IcFileEditResult> ValidateAsync(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits, CancellationToken cancellationToken)
    {
        return ValidationHandler is { } handler ? new ValueTask<IcFileEditResult>(handler(cancellationToken))
            : ValidationResult is { } result ? ValueTask.FromResult(result) : inner.ValidateAsync(document, edits, cancellationToken);
    }

    public async ValueTask<IcFileEditResult> SaveAsync(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits, CancellationToken cancellationToken)
    {
        SavedEdits = edits;
        return WriteResult ?? Project(await inner.SaveAsync(document, edits, cancellationToken));
    }

    public async ValueTask<IcFileEditResult> RestoreFieldAsync(IcFileEditDocument document, string fieldId, CancellationToken cancellationToken)
    {
        RestoredFields.Add(fieldId);
        return WriteResult ?? Project(await inner.RestoreFieldAsync(document, fieldId, cancellationToken));
    }

    public async ValueTask<IcFileEditResult> RestoreFileAsync(IcFileEditDocument document, CancellationToken cancellationToken)
    {
        RestoreFiles++;
        return WriteResult ?? Project(await inner.RestoreFileAsync(document, cancellationToken));
    }

    private IcFileEditResult Project(IcFileEditResult result)
    {
        return result switch
        {
            IcFileEditResult.Opened opened => new IcFileEditResult.Opened(ProjectDocument(opened.Document)),
            IcFileEditResult.Saved saved => new IcFileEditResult.Saved(ProjectDocument(saved.Document)),
            _ => result,
        };
    }

    private IcFileEditDocument ProjectDocument(IcFileEditDocument document)
    {
        return DocumentProjection?.Invoke(document) ?? (tree ? Tree(document) : document);
    }

    private static IcFileEditDocument Tree(IcFileEditDocument document)
    {
        string[] labels = ["ic.field.start", "ic.field.end", "ic.field.access"];
        IcFileField[] fields = [.. document.Fields.Take(9).Select((field, index) => field with
        {
            LabelKey = labels[index % 3],
            AllowedValues = [],
        })];
        static IcFileField Group(string id, string label, ImmutableArray<IcFileField> children)
        {
            return new IcFileField(id, label, null, IcFileFieldKind.Group, [], null, null, children);
        }
        return document with
        {
            Fields =
            [
                new IcFileField("ic", "ic.field.ic", new NvtFwCombiner.Application.UiPorts.RuleValue.Text("NT51926"),
                    IcFileFieldKind.Text, [], null, UiPortSamples.Message("ic.field.read-only"), []),
                Group("regions", "ic.field.regions",
                [
                    Group("tp", "tp-code", [.. fields.Take(3)]),
                    Group("customer", "customer-info", [.. fields.Skip(3).Take(3)]),
                    Group("dp", "dp", [.. fields.Skip(6).Take(3)]),
                ]),
                Group("fields", "ic.field.fields", [document.Fields[9] with { AllowedValues = [] }]),
            ],
        };
    }
}

internal sealed class IcEditorSessionProbe(FakeIcFileStateSession inner) : IIcFileStateSession
{
    internal int ReloadCalls { get; private set; }
    public IcFileStateSnapshot Current => inner.Current;
    public event EventHandler<IcFileStateSnapshot>? Changed
    {
        add => inner.Changed += value;
        remove => inner.Changed -= value;
    }

    public ValueTask<IcFileStateSnapshot> ReloadAsync(CancellationToken cancellationToken)
    {
        ReloadCalls++;
        return inner.ReloadAsync(cancellationToken);
    }
}
