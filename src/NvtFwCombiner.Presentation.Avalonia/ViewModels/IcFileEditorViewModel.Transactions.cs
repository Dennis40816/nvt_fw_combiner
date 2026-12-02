using System.Collections.Immutable;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class IcFileEditorViewModel
{
    private void Edited()
    {
        if (_adopting)
        {
            return;
        }
        CancelValidation();
        RefreshActions();
        if (_document is not null && _lifetime is not null)
        {
            PendingValidation = ValidateDraftAsync();
        }
    }

    private void CancelValidation()
    {
        _revision++;
        _validation?.Cancel();
        _validated = false;
        IsValidating = false;
    }

    private ImmutableArray<IcFileEdit> Edits()
    {
        return [.. Fields.Values.Where(static field => field.IsChanged && field.IsEditable && field.ParsedValue is not null)
            .Select(field => new IcFileEdit(field.Id, field.ParsedValue!, Reason))];
    }

    private async Task ValidateDraftAsync()
    {
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime!.Token);
        _validation = cancellation;
        long revision = _revision;
        IsValidating = true;
        RefreshActions();
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation.Token);
            IcFileEditDocument document = _document!;
            IcFileEditResult result = await _editor.ValidateAsync(document, Edits(), cancellation.Token);
            if (cancellation.IsCancellationRequested || revision != _revision)
            {
                return;
            }
            ApplyResult(result);
            List<IcEditorIssue> issues = [.. Issues];
            foreach (IcEditorField field in Fields.Values.Where(static field => field.IsChanged && field.ParsedValue is null))
            {
                field.Issue = Text.InvalidNumber;
                issues.Add(new IcEditorIssue(field.Id, field.Issue));
            }
            Issues = issues;
            _validated = result is IcFileEditResult.Valid && Issues.Count == 0 && !CanReload;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // A newer draft or a detached owner superseded this result.
        }
        finally
        {
            if (ReferenceEquals(_validation, cancellation))
            {
                _validation = null;
                IsValidating = false;
                RefreshActions();
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (CanSave)
        {
            _ = await PersistAsync(token => _editor.SaveAsync(_document!, Edits(), token), revalidate: false);
        }
    }

    [RelayCommand]
    private void RestoreFile()
    {
        if (_document is null || IsBusy)
        {
            return;
        }
        Confirmation = Text.RestoreQuestion;
        IsRestoreConfirmation = true;
        _confirmedAction = () => PersistAsync(token => _editor.RestoreFileAsync(_document, token));
        IsConfirmationOpen = true;
    }

    internal async Task RestoreFieldAsync(string id)
    {
        if (_document is null || IsBusy || !Fields.TryGetValue(id, out IcEditorField? field) || !field.IsEditable)
        {
            return;
        }
        Dictionary<string, string> drafts = Fields.Values.Where(item => item.IsChanged && item.Id != id)
            .ToDictionary(static item => item.Id, static item => item.Draft, StringComparer.Ordinal);
        string reason = Reason;
        bool saved = await PersistAsync(token => _editor.RestoreFieldAsync(_document, id, token));
        if (saved)
        {
            _adopting = true;
            foreach ((string key, string draft) in drafts)
            {
                if (Fields.TryGetValue(key, out IcEditorField? remaining))
                {
                    remaining.Draft = draft;
                }
            }
            Reason = reason;
            _adopting = false;
            Edited();
        }
    }

    private async Task<bool> PersistAsync(Func<CancellationToken, ValueTask<IcFileEditResult>> operation, bool revalidate = true)
    {
        if (_lifetime is null || IsBusy)
        {
            return false;
        }
        CancelValidation();
        _requestedIcId = _document?.IcId;
        CancellationToken token = _lifetime.Token;
        IsBusy = true;
        RefreshActions();
        try
        {
            IcFileEditResult result = await operation(token);
            if (token.IsCancellationRequested)
            {
                return false;
            }
            ApplyResult(result);
            if (revalidate && result is not IcFileEditResult.Saved)
            {
                Edited();
            }
            return result is IcFileEditResult.Saved;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                IsBusy = false;
                RefreshActions();
            }
        }
    }

    private void ApplyResult(IcFileEditResult result)
    {
        _validated = false;
        SaveBlock = result switch
        {
            IcFileEditResult.Invalid => Text.SaveBlocked("Invalid"),
            IcFileEditResult.BaseChanged => Text.SaveBlocked("BaseChanged"),
            IcFileEditResult.CannotWrite => Text.SaveBlocked("CannotWrite"),
            IcFileEditResult.NotFound => Text.SaveBlocked("NotFound"),
            IcFileEditResult.Unavailable => Text.SaveBlocked("Unavailable"),
            _ => null,
        };
        foreach (IcEditorField field in Fields.Values)
        {
            field.Issue = string.Empty;
        }
        Issues = [];
        switch (result)
        {
            case IcFileEditResult.Opened opened:
                AdoptDocument(opened.Document);
                break;
            case IcFileEditResult.Saved saved:
                AdoptDocument(saved.Document);
                Status = Text.Saved;
                break;
            case IcFileEditResult.Valid:
                if (!CanReload)
                {
                    Status = string.Empty;
                }
                break;
            case IcFileEditResult.Invalid invalid:
                Issues = [.. invalid.Issues.Where(static issue => issue.Message.Code != "ic.change.MissingReason")
                    .Select(issue => new IcEditorIssue(issue.FieldId, Text.Message(issue.Message)))];
                foreach (IcEditorIssue issue in Issues)
                {
                    if (Fields.TryGetValue(issue.FieldId, out IcEditorField? field))
                    {
                        field.Issue = string.Join(Environment.NewLine, Issues.Where(item => item.FieldId == field.Id)
                            .Select(static item => item.Message));
                    }
                }
                // The Issues panel already shows field issues; a status line would repeat them.
                Status = Issues.Count > 0 ? string.Empty
                    : invalid.Issues.Any(static issue => issue.Message.Code == "ic.change.MissingReason")
                        ? Text.MissingReason : Text.Result("Invalid");
                break;
            case IcFileEditResult.BaseChanged:
                MarkStale();
                break;
            case IcFileEditResult.CannotWrite cannotWrite:
                Status = Text.Result("CannotWrite") + " · " + Text.Message(cannotWrite.Message);
                break;
            case IcFileEditResult.NotFound notFound:
                MarkStale();
                Status = Text.Result("NotFound") + " · " + Text.Message(notFound.Message);
                break;
            case IcFileEditResult.Unavailable unavailable:
                Status = Text.Result("Unavailable") + " · " + Text.Message(unavailable.Message);
                break;
            default:
                break;
        }
        IEnumerable<UiPortMessage> messages = result switch
        {
            IcFileEditResult.Invalid invalid => invalid.Issues.Select(static issue => issue.Message),
            IcFileEditResult.CannotWrite cannotWrite => [cannotWrite.Message],
            IcFileEditResult.NotFound notFound => [notFound.Message],
            IcFileEditResult.Unavailable unavailable => [unavailable.Message],
            _ => [],
        };
        if (messages.Any(static message => message.Code is "ic.change.HashMismatch" or "ic.change.BaseChanged"))
        {
            MarkStale();
        }
        RefreshActions();
    }

    private void MarkStale()
    {
        CancelValidation();
        CanReload = true;
        SaveBlock = Text.SaveBlocked("BaseChanged");
        Status = Text.Result("BaseChanged");
        RefreshActions();
    }
}
