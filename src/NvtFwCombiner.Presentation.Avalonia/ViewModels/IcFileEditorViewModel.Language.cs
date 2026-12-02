namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class IcFileEditorViewModel
{
    internal void ChangeLanguage(bool chinese)
    {
        CancelValidation();
        Text = new IcEditorText(chinese);
        if (_document is not null)
        {
            Dictionary<string, string> drafts = Fields.Values.ToDictionary(static field => field.Id,
                static field => field.Draft, StringComparer.Ordinal);
            string reason = Reason;
            AdoptDocument(_document, preserveStale: true);
            _adopting = true;
            foreach ((string id, string draft) in drafts)
            {
                Fields[id].Draft = draft;
            }
            Reason = reason;
            _adopting = false;
        }
        OnPropertyChanged(nameof(Text));
        AdoptSnapshot(_snapshot);
        Edited();
    }
}
