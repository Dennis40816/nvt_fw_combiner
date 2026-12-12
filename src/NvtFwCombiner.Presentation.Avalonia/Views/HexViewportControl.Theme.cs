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
        if (Equals(_resolvedTheme, theme))
        {
            return;
        }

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
        ChangedPen = new Pen(Resource<IBrush>("NfcCautionBorderSoftBrush"), 1);
        StructuralPen = new Pen(HistoryFeedbackAccentBrush, 1.5);
        HoverPen = new Pen(Resource<IBrush>("NfcInfoTextBrush"), 1.5);
        SearchMatchPen = new Pen(Resource<IBrush>("NfcSuccessAccentBrush"), 1);
        ReferenceChangedPen = new Pen(Resource<IBrush>("NfcHexOriginalChangedBorderBrush"), 1);

        FontFamily fontFamily = Resource<FontFamily>("NfcTechnicalFontFamily");
        NormalTypeface = new Typeface(fontFamily);
        StrongTypeface = new Typeface(fontFamily, FontStyle.Normal, FontWeight.SemiBold);
        IBrush changedText = Resource<IBrush>("NfcCautionTextBrush");
        IBrush searchText = Resource<IBrush>("NfcSuccessTextBrush");
        _normalHex = CreateHexTextCache(NormalTextBrush, NormalTypeface);
        _selectedHex = CreateHexTextCache(SelectedTextBrush, StrongTypeface);
        _changedHex = CreateHexTextCache(changedText, StrongTypeface);
        _structuralHex = CreateHexTextCache(StructuralTextBrush, NormalTypeface);
        _referenceHex = CreateHexTextCache(ReferenceTextBrush, NormalTypeface);
        _referenceChangedHex = CreateHexTextCache(ReferenceTextBrush, StrongTypeface);
        _searchMatchHex = CreateHexTextCache(searchText, StrongTypeface);
        _normalAscii = CreateAsciiTextCache(Resource<IBrush>("NfcTextSecondaryBrush"), NormalTypeface);
        _changedAscii = CreateAsciiTextCache(changedText, StrongTypeface);
        _referenceAscii = CreateAsciiTextCache(ReferenceTextBrush, NormalTypeface);
        _referenceChangedAscii = CreateAsciiTextCache(ReferenceTextBrush, StrongTypeface);
        _structuralAscii = CreateAsciiTextCache(StructuralTextBrush, NormalTypeface);
        _searchMatchAscii = CreateAsciiTextCache(searchText, StrongTypeface);
        RefreshHistoryFeedbackBrush();
        _resolvedTheme = theme;
    }
}
