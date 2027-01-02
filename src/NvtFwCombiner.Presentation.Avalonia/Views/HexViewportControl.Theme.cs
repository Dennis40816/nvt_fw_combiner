using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class HexViewportControl
{
    private static readonly IPen NoPen = new ImmutablePen(Brushes.Transparent);
    private ThemeVariant? _resolvedTheme;
    private Typeface NormalTypeface { get; set; }
    private Typeface StrongTypeface { get; set; }
    private CellText _normal, _selected, _changed, _structural, _searchMatch;
    private CellText _reference, _referenceChanged;
    private CellText _diagnosticError;
    private IBrush DiagnosticErrorBrush { get; set; } = Brushes.Transparent;
    private IPen DiagnosticErrorPen { get; set; } = NoPen;

    // Resolved together before drawing. Per-cell rendering never looks up a resource.
    private IBrush NormalTextBrush { get; set; } = Brushes.Transparent;
    private IBrush SelectedTextBrush { get; set; } = Brushes.Transparent;
    private IBrush StructuralTextBrush { get; set; } = Brushes.Transparent;
    private IBrush ReferenceTextBrush { get; set; } = Brushes.Transparent;
    private IBrush SelectedBrush { get; set; } = Brushes.Transparent;
    private IBrush SelectedRowBrush { get; set; } = Brushes.Transparent;
    private IBrush ChangedBrush { get; set; } = Brushes.Transparent;
    private IBrush ChangedRowBrush { get; set; } = Brushes.Transparent;
    private IBrush ReferenceRowBrush { get; set; } = Brushes.Transparent;
    private IBrush ReferenceChangedBrush { get; set; } = Brushes.Transparent;
    private IBrush ReferenceMarkerBrush { get; set; } = Brushes.Transparent;
    private IBrush StructuralLabelBrush { get; set; } = Brushes.Transparent;
    private IBrush SearchMatchBrush { get; set; } = Brushes.Transparent;
    private IBrush ChangedMarkerBrush { get; set; } = Brushes.Transparent;
    private IBrush HistoryFeedbackAccentBrush { get; set; } = Brushes.Transparent;
    private IPen SelectedPen { get; set; } = NoPen;
    private IPen ChangedPen { get; set; } = NoPen;
    private IPen StructuralPen { get; set; } = NoPen;
    private IPen HoverPen { get; set; } = NoPen;
    private IPen SearchMatchPen { get; set; } = NoPen;
    private IPen ReferenceChangedPen { get; set; } = NoPen;

    private void OnActualThemeVariantChanged(object? sender, EventArgs eventArgs)
    {
        _resolvedTheme = null;
        InvalidateVisual();
    }

    private void EnsureThemePalette()
    {
        ThemeVariant theme = ActualThemeVariant;
        if (Equals(_resolvedTheme, theme)) { return; }

        T Resource<T>(string key)
        {
            return this.TryFindResource(key, theme, out object? value) && value is T resource
                ? resource
                : throw new InvalidOperationException($"Hex viewport resource '{key}' is unavailable for {theme}.");
        }

        NormalTextBrush = Resource<IBrush>("NfcTextBrush");
        SelectedTextBrush = Resource<IBrush>("NfcAccentStrongBrush");
        StructuralTextBrush = Resource<IBrush>("NfcReferenceInputTextBrush");
        ReferenceTextBrush = Resource<IBrush>("NfcHexOriginalTextBrush");
        SelectedBrush = Resource<IBrush>("NfcInfoSurfaceStrongBrush");
        SelectedRowBrush = Resource<IBrush>("NfcAccentSurfaceSubtleBrush");
        ChangedBrush = Resource<IBrush>("NfcCautionSurfaceBrush");
        ChangedRowBrush = Resource<IBrush>("NfcWarningSurfaceBrush");
        ReferenceRowBrush = Resource<IBrush>("NfcHexOriginalRowSurfaceBrush");
        ReferenceChangedBrush = Resource<IBrush>("NfcHexOriginalChangedSurfaceBrush");
        ReferenceMarkerBrush = Resource<IBrush>("NfcHexOriginalMarkerBrush");
        StructuralLabelBrush = Resource<IBrush>("NfcReferenceInputSurfaceBrush");
        SearchMatchBrush = Resource<IBrush>("NfcSuccessSurfaceBrush");
        ChangedMarkerBrush = Resource<IBrush>("NfcWarningAccentStrongBrush");
        HistoryFeedbackAccentBrush = Resource<IBrush>("NfcHexEditorAccentBrush");

        SelectedPen = new Pen(Resource<IBrush>("NfcAccentBrush"), 1);
        ChangedPen = new Pen(Resource<IBrush>("NfcToolCautionBorderSoftBrush"), 1);
        StructuralPen = new Pen(HistoryFeedbackAccentBrush, 1.5);
        HoverPen = new Pen(Resource<IBrush>("NfcInfoTextBrush"), 1.5);
        SearchMatchPen = new Pen(Resource<IBrush>("NfcSuccessAccentBrush"), 1);
        ReferenceChangedPen = new Pen(Resource<IBrush>("NfcHexOriginalChangedBorderBrush"), 1);

        FontFamily fontFamily = Resource<FontFamily>("NfcTechnicalFontFamily");
        NormalTypeface = new Typeface(fontFamily);
        StrongTypeface = new Typeface(fontFamily, FontStyle.Normal, FontWeight.SemiBold);
        _normal = CreateCellText(NormalTextBrush, NormalTypeface, Resource<IBrush>("NfcTextSecondaryBrush"));
        _selected = new(CreateHexTextCache(SelectedTextBrush, StrongTypeface), _normal.Ascii);
        _changed = CreateCellText(Resource<IBrush>("NfcCautionTextBrush"), StrongTypeface);
        _diagnosticError = CreateCellText(Resource<IBrush>("NfcDangerTextBrush"), StrongTypeface);
        DiagnosticErrorBrush = Resource<IBrush>("NfcDangerSurfaceBrush");
        DiagnosticErrorPen = new Pen(Resource<IBrush>("NfcToolCriticalBorderBrush"), 2);
        _structural = CreateCellText(StructuralTextBrush, NormalTypeface);
        _reference = CreateCellText(ReferenceTextBrush, NormalTypeface);
        _referenceChanged = CreateCellText(ReferenceTextBrush, StrongTypeface);
        _searchMatch = CreateCellText(Resource<IBrush>("NfcSuccessTextBrush"), StrongTypeface);
        RefreshHistoryFeedbackBrush();
        _resolvedTheme = theme;
    }
}
