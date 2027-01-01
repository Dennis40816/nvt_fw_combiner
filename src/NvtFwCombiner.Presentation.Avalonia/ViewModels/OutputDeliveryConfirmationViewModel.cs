using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.UserScripts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record OutputDeliveryRequest(
    CompositionOutputBundleProposal Proposal,
    bool IsReplaceOutput,
    CompositionAdditionalDeliveryPlan? AdditionalDelivery,
    Func<bool> IsCurrent,
    ReplacePresentationViewModel? CtrlRamOptions,
    Func<Task<bool>>? PrepareModeSpecificAsync,
    Action? Cancel,
    Func<RunDestination, Task> ExecuteAsync,
    UserScriptRunPreparation? Scripts = null,
    OutputFillByteOptionsViewModel? FillByte = null,
    ScriptSkipChoice? ScriptSkips = null);

/// <summary>The global scripts a Saved Rule of the current layout leaves unchecked (ADR 0086).</summary>
internal sealed class ScriptSkipChoice
{
    public ImmutableArray<UserScriptIdentity> Skipped { get; set; } = [];

    // The IC the choice belongs to; another IC starts without one.
    public string? Ic { get; set; }

    // A listed name takes the choice of this Build; a script this computer does not list keeps its entry.
    public void TakeBuild(IReadOnlyList<ScriptRunRow> listed, IEnumerable<UserScriptIdentity> skipped)
    {
        Skipped = [.. Skipped.Where(old => listed.All(row => row.Identity.Name != old.Name)),
            .. skipped.Distinct()];
    }
}

internal sealed class ScriptRunRow(UserScriptBuildChoice choice, Action selectionChanged) : ObservableObject
{
    public UserScriptIdentity Identity => choice.Script;
    internal UserScriptStoreFailure? Failure => choice.Failure;

    public bool? IsRun
    {
        get => choice.Run;
        set
        {
            if (SetProperty(ref choice, choice with { Run = value })) { selectionChanged(); }
        }
    }
}

/// <summary>Shared pre-delivery confirmation state for every GUI Build entry point.</summary>
internal sealed partial class OutputDeliveryConfirmationViewModel : ObservableObject
{
    private readonly ICompositionOutputNaming _outputNaming;
    private readonly Func<ShellTextResources> _text;
    private readonly Func<string, string?>? _issueLocationName;
    private OutputDeliveryRequest? _request;
    private OutputDeliveryRequest? _preparedSuccessorOf;
    private long _preparedSuccessorGeneration;
    private bool _preserveCancelledDeliveryState;
    private bool _nonAbBundleEnabled;
    private bool ProposalIsCurrent { get; set; } = true;

    internal OutputDeliveryConfirmationViewModel(
        ICompositionOutputNaming outputNaming,
        Func<ShellTextResources> text,
        Func<string, string?>? issueLocationName = null,
        NvtFwCombiner.Application.UiPorts.IVendorOptionsSession? vendorOptionsSession = null)
    {
        _outputNaming = outputNaming ?? throw new ArgumentNullException(nameof(outputNaming));
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _issueLocationName = issueLocationName;
        VendorOptions = new VendorOptionsViewModel(vendorOptionsSession, text, RefreshVendorOptions);
        CancelCommand = new RelayCommand(Cancel);
    }

    public ShellTextResources Text => _text();

    public bool IsOpen { get; private set; }

    public bool BundleEnabled { get; private set; }

    public bool AdditionalDeliveryEnabled { get; private set; }

    public bool ShowsAdditionalDelivery => _request?.Proposal.AbAFlashCode is not null;

    public bool OffersAdditionalDelivery => _request?.Proposal.AbAFlashCode?.Delivery is not null;

    public string? AdditionalDeliveryReason => _request?.Proposal.AbAFlashCode?.UnavailableReason is { } reason
        ? Text.Format("OutputDeliveryAdditionalUnavailable", reason.Arguments[0]) : null;

    public bool IsReplaceOutput => _request?.IsReplaceOutput == true;

    public ReplacePresentationViewModel? CtrlRamOptions => _request?.CtrlRamOptions;

    public bool HasCtrlRamOptions => CtrlRamOptions is not null;

    public OutputFillByteOptionsViewModel? FillByteOptions => _request?.FillByte;

    public bool HasFillByteOptions => FillByteOptions is not null;

    public string OutputFileName { get; private set; } = string.Empty;

    public string CanonicalOutputFileName =>
        _request?.Proposal.OutputPreparation.OutputName.FileName ?? string.Empty;

    public bool IsOutputFileNameEditing { get; private set; }

    public bool CanEditOutputFileName => IsOpen;

    public bool OutputFileNameUsesAutomaticName => StringComparer.Ordinal.Equals(
        OutputFileName,
        CanonicalOutputFileName);

    public string AdditionalSuggestedFileName =>
        _request?.AdditionalDelivery?.SuggestedFileName ?? string.Empty;

    public IReadOnlyList<CompositionOutputBundleSourceSummary> Sources =>
        _request?.Proposal.Sources ?? [];

    public bool AreSourcesExpanded { get; private set; }

    public string SourcesSummary => string.Format(
        System.Globalization.CultureInfo.CurrentCulture,
        Text.OutputDeliverySourcesSummaryFormat,
        Sources.Count);

    public string BundleFolderName { get; private set; } = string.Empty;

    public string ParentDirectory { get; private set; } =
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public bool IsBundleDestinationEditing { get; private set; }

    public bool CanEditBundleDestination => BundleEnabled;

    public string ValidationMessage
    {
        get => BlockingScript switch
        {
            { Failure: { } failure } => new ScriptTextResources(Text.Language).Failure(failure),
            { } row => Text.Format("ScriptSkippedContentChanged", row.Identity.Name),
            null when field.Length != 0 => field,
            null when _nameEditReverted && ChangesFixedName(_revertedName.Field, _revertedName.Entered) =>
                Text.Get("OutputDeliveryNameFixed"),
            null when _nameEditReverted => Text.Format("OutputDeliveryNameRestored", NameFieldLabel(_revertedName.Field),
                _revertedName.Entered, _revertedName.Restored),
            null => string.Empty,
        };
        private set;
    } = string.Empty;

    private string NameFieldLabel(OutputNameField field)
    {
        return Text.Get(field switch
        {
            OutputNameField.Primary => "OutputLabel",
            OutputNameField.Additional => "OutputDeliveryAdditionalLabel",
            OutputNameField.Folder => "OutputDeliveryFolderNameLabel",
            _ => "OutputDeliveryFolderNameLabel",
        });
    }

    public bool IsBundleDestinationValid { get; private set; }

    public IReadOnlyList<ScriptRunRow> ScriptRows { get; private set; } = [];
    public bool HasScripts => ScriptRows.Count != 0;
    private ScriptRunRow? BlockingScript => ScriptRows.FirstOrDefault(static row => row.IsRun is null || row.Failure is not null);
    public bool NeedsScriptConsent => ScriptRows.Any(static row => row.IsRun == true);
    public string ScriptConsentSummary => !NeedsScriptConsent && BlockingScript is not null
        ? Text.Get("ScriptChoiceRequired")
        : Text.FormatScriptConsentSummary(ScriptRows.Count(static row => row.IsRun == true), ScriptRows.Count);
    internal IEnumerable<UserScriptIdentity> SkippedScripts =>
        ScriptRows.Where(static row => row.IsRun == false).Select(static row => row.Identity);
    internal IEnumerable<string> AllowedScriptHashes =>
        ScriptRows.Where(static row => row.IsRun == true).Select(static row => row.Identity.Sha256);

    [ObservableProperty]
    public partial bool AreScriptDetailsExpanded { get; set; }

    private void ScriptSelectionChanged()
    {
        ScriptsConsented = false;
        OnPropertyChanged(nameof(ScriptConsentSummary));
        OnPropertyChanged(nameof(NeedsScriptConsent));
        NotifyValidation();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    public partial bool ScriptsConsented { get; set; }

    public bool CanConfirm => IsScriptLengthConfirmation ||
        (BlockingScript is null && (!NeedsScriptConsent || ScriptsConsented) &&
         ProposalIsCurrent && IsOutputNameValid && (FillByteOptions?.IsValid ?? true) &&
         (!BundleEnabled || IsBundleDestinationValid));

    public IRelayCommand CancelCommand { get; }

    internal long BeginPreparation()
    {
        return ++PreparationGeneration;
    }

    internal long PreparationGeneration { get; private set; }

    internal bool IsPreparationCurrent(long generation)
    {
        return generation == PreparationGeneration;
    }

    internal void Open(OutputDeliveryRequest request, bool preserveDeliveryState = false, bool preparedSuccessor = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        _preparedSuccessorOf = preparedSuccessor && IsOpen ? _request : null;
        _ = BeginPreparation();
        _preparedSuccessorGeneration = PreparationGeneration;
        ProposalIsCurrent = true;
        bool preserveBundleChoice = preserveDeliveryState || preparedSuccessor;
        preserveDeliveryState |= _preserveCancelledDeliveryState &&
            _request is { } previous && previous.IsReplaceOutput == request.IsReplaceOutput && previous.IsCurrent();
        _preserveCancelledDeliveryState = false;
        _nameEditReverted = false;
        bool preserveCustomOutputName =
            preserveDeliveryState &&
            !OutputFileNameUsesAutomaticName;
        bool preserveAdditionalName = preserveDeliveryState &&
            _request is { } previousRequest && previousRequest.IsCurrent() &&
            previousRequest.AdditionalDelivery is { } previousDelivery && request.AdditionalDelivery is { } nextDelivery &&
            previousDelivery.ProfileId == nextDelivery.ProfileId && previousDelivery.DeliveryKind == nextDelivery.DeliveryKind &&
            previousDelivery.SourceRange == nextDelivery.SourceRange && !AdditionalOutputFileNameUsesAutomaticName;
        // A successor keeps the selection even when every script was skipped and no consent was needed.
        bool keepConsent = _preparedSuccessorOf?.Scripts is { } before && ReferenceEquals(before, request.Scripts);
        _request = request;
        if (!keepConsent)
        {
            ScriptRows = request.Scripts is { } scripts
                ? [.. scripts.Choices.Select(choice => new ScriptRunRow(choice, ScriptSelectionChanged))] : [];
            ScriptSelectionChanged();
            OnPropertyChanged(nameof(ScriptRows));
            OnPropertyChanged(nameof(HasScripts));
        }
        AreScriptDetailsExpanded = BlockingScript is not null;
        VendorOptions.Open(request.Proposal.VendorOptions);
        AreSourcesExpanded = false;
        IsBundleDestinationEditing = false;
        if (!preserveCustomOutputName)
        {
            ResetOutputFileName();
        }
        if (!preserveAdditionalName) { ResetAdditionalOutputFileName(); }

        if (!preserveBundleChoice)
        {
            BundleEnabled = request.Proposal.DefaultBundleEnabled ?? _nonAbBundleEnabled;
        }
        if (!preserveDeliveryState)
        {
            BundleFolderName = request.Proposal.FolderName;
            _acceptedBundleFolderName = BundleFolderName;
        }

        IsOpen = true;
        AdditionalDeliveryEnabled = preserveDeliveryState &&
            AdditionalDeliveryEnabled &&
            request.AdditionalDelivery is not null;
        _ = RefreshValidation();
        NotifyAll();
    }

    internal void SetBundleEnabled(bool enabled)
    {
        BundleEnabled = enabled;
        if (_request?.Proposal.DefaultBundleEnabled is null)
        {
            _nonAbBundleEnabled = enabled;
        }
        if (!enabled)
        {
            IsBundleDestinationEditing = false;
        }

        _ = RefreshValidation();
        OnPropertyChanged(nameof(BundleEnabled));
        OnPropertyChanged(nameof(CanEditOutputFileName));
        OnPropertyChanged(nameof(CanEditBundleDestination));
        OnPropertyChanged(nameof(IsBundleDestinationEditing));
        NotifySummary();
        OnPropertyChanged(nameof(CanConfirm));
    }

    internal void RefreshFillByte()
    {
        _ = RefreshValidation();
        OnPropertyChanged(nameof(CanConfirm));
    }

    internal void SetSourcesExpanded(bool expanded)
    {
        AreSourcesExpanded = expanded;
        OnPropertyChanged(nameof(AreSourcesExpanded));
    }

    internal void SetAdditionalDeliveryEnabled(bool enabled)
    {
        AdditionalDeliveryEnabled = OffersAdditionalDelivery && enabled;
        _ = RefreshValidation();
        NotifyAdditionalName();
        OnPropertyChanged(nameof(AdditionalDeliveryEnabled));
        NotifySummary();
        OnPropertyChanged(nameof(CanConfirm));
    }

    internal void SetBundleFolderName(string value)
    {
        if (StringComparer.Ordinal.Equals(BundleFolderName, value)) { return; }
        _nameEditReverted = false;
        BundleFolderName = value ?? string.Empty;
        _ = RefreshValidation();
        OnPropertyChanged(nameof(BundleFolderName));
    }

    internal void SetParentDirectory(string value)
    {
        ParentDirectory = value ?? string.Empty;
        _ = RefreshValidation();
        OnPropertyChanged(nameof(ParentDirectory));
    }

    internal async Task ConfirmLooseAsync(RunDestination.Loose destination, bool prepareModeSpecific = true)
    {
        _ = RefreshValidation();
        await ConfirmAsync(destination, prepareModeSpecific);
    }

    internal Task ConfirmBundleAsync()
    {
        return ConfirmAsync(destination: null, prepareModeSpecific: true);
    }

    private async Task ConfirmAsync(RunDestination? destination, bool prepareModeSpecific)
    {
        if (!CanConfirm) { return; }
        if (prepareModeSpecific && !await PrepareModeSpecificAsync())
        {
            return;
        }

        OutputDeliveryRequest request = RequireOpenRequest();
        if (!await EnsureCurrentAsync(request))
        {
            return;
        }

        CompositionOutputBundleIntent? intent = RefreshValidation();
        if (!CanConfirm) { return; }
        if (destination is null)
        {
            if (intent is null || !IsBundleDestinationValid) { return; }
            destination = new RunDestination.Bundle(intent);
        }

        VendorOptions.Close(restore: false);
        IsOpen = false;
        OnPropertyChanged(nameof(IsOpen));
        request.ScriptSkips?.TakeBuild(ScriptRows, SkippedScripts);
        await request.ExecuteAsync(destination);
    }

    internal void ApplyLanguageChanged()
    {
        VendorOptions.Refresh();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(AdditionalDeliveryReason));
        OnPropertyChanged(nameof(ScriptOutputLengthWarning));
        OnPropertyChanged(nameof(ScriptConsentSummary));
        OnPropertyChanged(nameof(SourcesSummary));
        NotifySummary();
        _ = RefreshValidation();
    }

    private void Cancel()
    {
        if (_scriptLengthConfirmation is { } confirmation)
        {
            _ = confirmation.TrySetResult(false);
            return;
        }
        _ = BeginPreparation();
        _preparedSuccessorOf = null;
        _preserveCancelledDeliveryState |= IsOpen;
        VendorOptions.Close(restore: true);
        _request?.Cancel?.Invoke();
        IsOpen = false;
        OnPropertyChanged(nameof(IsOpen));
    }

    internal async Task<bool> PrepareModeSpecificAsync()
    {
        OutputDeliveryRequest request = RequireOpenRequest();
        long generation = PreparationGeneration;
        bool prepared = request.PrepareModeSpecificAsync is null ||
            await request.PrepareModeSpecificAsync();
        return prepared && IsOpen &&
            ((ReferenceEquals(_request, request) && IsPreparationCurrent(generation)) ||
             (ReferenceEquals(_preparedSuccessorOf, request) &&
              IsPreparationCurrent(_preparedSuccessorGeneration)));
    }

    private OutputDeliveryRequest RequireOpenRequest()
    {
        return IsOpen && _request is { } request
            ? request
            : throw new InvalidOperationException("Output delivery confirmation is not open.");
    }

    private async Task<bool> EnsureCurrentAsync(OutputDeliveryRequest request)
    {
        bool current = request.IsCurrent() &&
            await _outputNaming.IsProposalCurrentAsync(request.Proposal, CancellationToken.None);
        if (!ReferenceEquals(_request, request) || !IsOpen)
        {
            return false;
        }

        if (current && request.IsCurrent())
        {
            return true;
        }

        IsBundleDestinationValid = false;
        ProposalIsCurrent = false;
        ValidationMessage = Text.OutputDeliveryStaleAcceptedSession;
        NotifyValidation();
        return false;
    }

    private CompositionOutputBundleIntent? RefreshValidation()
    {
        (OutputNameField Field, string Name) checkedName = (OutputNameField.Primary, DeliveryOutputFileName);
        CompositionOutputBundleValidationIssue? nameIssue = _outputNaming.ValidateName(checkedName.Name);
        if (nameIssue is null && AdditionalDeliveryEnabled)
        {
            checkedName = (OutputNameField.Additional, DeliveryAdditionalOutputFileName);
            nameIssue = _outputNaming.ValidateName(checkedName.Name);
        }
        IsOutputNameValid = nameIssue is null;
        if (FillByteOptions is { IsValid: false })
        {
            IsBundleDestinationValid = false;
            ValidationMessage = Text.Format("OutputFillByteFix", FillByteOptions.CustomText);
            NotifyValidation();
            return null;
        }

        if (!ProposalIsCurrent)
        {
            IsBundleDestinationValid = false;
            ValidationMessage = Text.OutputDeliveryStaleAcceptedSession;
            NotifyValidation();
            return null;
        }

        if (ChangesFixedName(OutputNameField.Primary, OutputFileName))
        {
            IsOutputNameValid = IsBundleDestinationValid = false;
            ValidationMessage = Text.Get("OutputDeliveryNameFixed");
            NotifyValidation();
            return null;
        }

        if (nameIssue is not null)
        {
            IsBundleDestinationValid = false;
            ValidationMessage = DestinationIssueText(nameIssue,
                Text.Format("OutputDeliveryRefusedName", NameFieldLabel(checkedName.Field), checkedName.Name));
            NotifyValidation();
            return null;
        }

        if (!BundleEnabled || _request is null ||
            string.IsNullOrWhiteSpace(ParentDirectory) ||
            string.IsNullOrWhiteSpace(BundleFolderName))
        {
            IsBundleDestinationValid = false;
            ValidationMessage = BundleEnabled
                ? FormatDestinationIssue("OutputDeliveryDestinationRequired")
                : string.Empty;
            NotifyValidation();
            return null;
        }

        try
        {
            CompositionOutputBundleIntent intent = CreateBundleIntent(
                BundleFolderName, OutputFileName, AdditionalOutputFileName);
            ApplyValidation(_outputNaming.ValidateBundleDestination(intent));
            return intent;
        }
        catch (ArgumentException exception)
        {
            IsBundleDestinationValid = false;
            ValidationMessage = FormatDestinationIssue(exception.ParamName == "folderName"
                ? "OutputDeliveryFolderNameInvalid"
                : "OutputDeliveryDestinationInvalid");
            NotifyValidation();
            return null;
        }
    }

    private void ResetOutputFileName()
    {
        OutputFileName = CanonicalOutputFileName;
        _acceptedOutputFileName = OutputFileName;
        IsOutputFileNameEditing = false;
        OnPropertyChanged(nameof(OutputFileName));
        OnPropertyChanged(nameof(IsOutputFileNameEditing));
        OnPropertyChanged(nameof(OutputFileNameUsesAutomaticName));
    }

    private void ApplyValidation(CompositionOutputBundleDestinationValidation validation)
    {
        IsBundleDestinationValid = validation.IsValid;
        ValidationMessage = validation.Issues.Count == 0
            ? string.Empty
            : DestinationIssueText(validation.Issues[0]);
        NotifyValidation();
    }

    private string DestinationIssueText(CompositionOutputBundleValidationIssue issue, string? refusedName = null)
    {
        return FormatDestinationIssue(issue.Code switch
        {
            CompositionOutputBundleValidationIssueCodes.NameInvalid => "OutputDeliveryNameInvalid",
            CompositionOutputBundleValidationIssueCodes.NameReserved => "OutputDeliveryNameReserved",
            CompositionOutputBundleValidationIssueCodes.PathTooLong => "OutputDeliveryPathTooLong",
            CompositionOutputBundleValidationIssueCodes.ParentInvalid => "OutputDeliveryParentInvalid",
            CompositionOutputBundleValidationIssueCodes.ProtectedAlias => "OutputDeliveryProtectedAlias",
            _ => "OutputDeliveryDestinationInvalid",
        }, refusedName);
    }

    /// <summary>Names the one refused name; without one, lists every entered name.</summary>
    private string FormatDestinationIssue(string key, string? refusedName = null)
    {
        bool chinese = Text.Language == ShellLanguage.ChineseTraditional;
        string quotes = chinese ? "「{0}」" : "“{0}”";
        string parent = Path.GetFileName(Path.TrimEndingDirectorySeparator(ParentDirectory));
        return Text.Format(key, parent.Length == 0 ? ParentDirectory : parent, BundleFolderName,
            refusedName ?? string.Join(chinese ? "，" : ", ", new[] { DeliveryOutputFileName, AdditionalDeliveryEnabled ? DeliveryAdditionalOutputFileName : null,
                BundleEnabled ? BundleFolderName : null }.Where(name => name is not null).Select(name => string.Format(CultureInfo.InvariantCulture, quotes, name))));
    }

    public string FillByteValidationMessage => Text.Format("OutputFillByteValidation", FillByteOptions?.CustomText);

    private void NotifyValidation()
    {
        OnPropertyChanged(nameof(IsBundleDestinationValid));
        OnPropertyChanged(nameof(ValidationMessage));
        OnPropertyChanged(nameof(HasValidationMessage));
        OnPropertyChanged(nameof(FillByteValidationMessage));
        OnPropertyChanged(nameof(HasBlockingMessage));
        OnPropertyChanged(nameof(CanConfirm));
        NotifyVendorOptions();
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsOpen));
        OnPropertyChanged(nameof(OffersAdditionalDelivery));
        OnPropertyChanged(nameof(ShowsAdditionalDelivery));
        OnPropertyChanged(nameof(AdditionalDeliveryReason));
        OnPropertyChanged(nameof(IsReplaceOutput));
        OnPropertyChanged(nameof(CtrlRamOptions));
        OnPropertyChanged(nameof(HasCtrlRamOptions));
        OnPropertyChanged(nameof(FillByteOptions));
        OnPropertyChanged(nameof(HasFillByteOptions));
        OnPropertyChanged(nameof(OutputFileName));
        OnPropertyChanged(nameof(CanonicalOutputFileName));
        OnPropertyChanged(nameof(IsOutputFileNameEditing));
        OnPropertyChanged(nameof(CanEditOutputFileName));
        OnPropertyChanged(nameof(OutputFileNameUsesAutomaticName));
        OnPropertyChanged(nameof(AdditionalSuggestedFileName));
        NotifyAdditionalName();
        OnPropertyChanged(nameof(Sources));
        OnPropertyChanged(nameof(AreSourcesExpanded));
        OnPropertyChanged(nameof(SourcesSummary));
        OnPropertyChanged(nameof(BundleFolderName));
        OnPropertyChanged(nameof(ParentDirectory));
        OnPropertyChanged(nameof(BundleEnabled));
        OnPropertyChanged(nameof(IsBundleDestinationEditing));
        OnPropertyChanged(nameof(CanEditBundleDestination));
        OnPropertyChanged(nameof(AdditionalDeliveryEnabled));
        NotifySummary();
        NotifyValidation();
    }
}
