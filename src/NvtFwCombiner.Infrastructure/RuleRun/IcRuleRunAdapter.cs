// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.RuleRun;

// The switch must supply this from AcceptedSessionCompositionExecution admission,
// including the captured processor lease. A compiler observation grants no support.
internal sealed record IcRuleRuntimeContext(
    CompositionRunRequest Request, IcRuleCompileRequest Compilation,
    IExternalProcessor? Processor, ImmutableArray<RuleRunConfirmation> Confirmations, string BindingId, string LayoutId);

internal sealed record IcRunHandle(
    IcRuleSelection Selection, SavedRuleDocument? Saved, string? SourcePath,
    ImmutableArray<CompositionIssue> Notices) : RuleRunHandle
{
    internal IcRuleCompileRequest? Compilation { get; init; }
}

// Deliberately internal and unregistered. This is the only adapter that knows
// IC-rule declarations and immutable file snapshots. Neither callers nor rules supply an
// executable path. The accepted-session bridge is deleted after IC declarations
// own all admission/metadata/processor facts and route parity gates pass.
internal sealed partial class IcRuleRunAdapter(
    IcRuleCatalog catalog, SavedRuleIdHistory history,
    ImmutableDictionary<string, string> contentHashes,
    ILocalFileStore files, ISelectedFileContentInspector inspector,
    Func<RuleRunRequest, ImmutableDictionary<string, RuleRunSnapshot>, IcRuleSelection, CancellationToken,
        ValueTask<IcRuleRuntimeContext?>>? admitBuiltIn = null,
    ImmutableArray<NvtFwCombiner.Application.UserScripts.UserScriptSequenceStep> globalScripts = default,
    Func<Guid>? createRunNonce = null) : IRuleRunSource, IRuleRunScriptSource
{
    public ValueTask<RuleRunSourceResult<RuleRunDeclaration>> ResolveAsync(RuleRunRequest request, CancellationToken token)
    {
        return BoundaryAsync("resolve", async () =>
        {
            token.ThrowIfCancellationRequested();
            if (request.Rule is RuleReference.BuiltIn builtIn)
            {
                return ResolveBuiltIn(request, builtIn);
            }
            if (request.Rule is not RuleReference.SavedFile source || string.IsNullOrWhiteSpace(source.Path))
            {
                return Block<RuleRunDeclaration>("rule.reference.invalid", "rule");
            }
            string path = Path.GetFullPath(source.Path);
            string text = await files.ReadTextAsync(path, 1_048_576, token).ConfigureAwait(false);
            SavedRuleResult<SavedRuleDocument> parsed = SavedRuleReader.Read(text, SavedRuleScope.UserRule);
            if (parsed.Value is not { } document || !parsed.Succeeded)
            {
                return SavedBlock<RuleRunDeclaration>(parsed.Diagnostics);
            }
            SavedRuleResult<BoundSavedRule> bound = SavedRuleBinder.Bind(document, catalog, history, contentHashes, SavedRuleScope.UserRule);
            return bound.Value is { } saved && bound.Succeeded
                ? ResolveSaved(saved, path, bound.Diagnostics)
                : SavedBlock<RuleRunDeclaration>(bound.Diagnostics);
        });
    }

    private RuleRunSourceResult<RuleRunDeclaration> ResolveSaved(
        BoundSavedRule saved, string path, ImmutableArray<SavedRuleDiagnostic> diagnostics)
    {
        if (ValidateScripts(saved.Document) is { } scriptError)
        {
            return Block<RuleRunDeclaration>(scriptError, saved.Document.RuleId);
        }
        if (saved.BaseRuleId is null)
        {
            // v1 does not carry an initializer. Do not guess blank versus clone.
            return Block<RuleRunDeclaration>("rule.saved.initializer-required", saved.Document.RuleId);
        }
        IcRuleBinding[] bindings = [.. saved.Ic.Bindings.Values.Where(binding => binding.RuleId == saved.BaseRuleId &&
            binding.Plans.Any(link => link.LayoutId == saved.Layout.Id))];
        if (bindings.Length != 1)
        {
            return Block<RuleRunDeclaration>("rule.saved.base-ambiguous", saved.BaseRuleId);
        }
        ImmutableDictionary<string, IcFactValue> facts = saved.Document.Settings.ToImmutableDictionary(
            static setting => "setting." + setting.Id, static setting => setting.Value, StringComparer.Ordinal);
        IcPlanBinding[] links = [.. bindings[0].Plans.Where(link => link.LayoutId == saved.Layout.Id)];
        if (links.Length != 1)
        {
            return Block<RuleRunDeclaration>("rule.saved.base-ambiguous", saved.BaseRuleId);
        }
        IcRule parent = catalog.Rules[saved.BaseRuleId];
        IcRuleSelection basis = new(saved.Ic, bindings[0], saved.Layout, parent.Plans[links[0].PlanId],
            parent.Naming[links[0].NamingId], facts);
        return Ok(Declaration(new IcRunHandle(SavedRuleBinder.PrepareRunSelection(saved, basis), saved.Document with { IcId = saved.IcId }, path,
            [.. diagnostics.Select(static diagnostic => new CompositionIssue("rule.saved.notice", diagnostic.Code.ToString(),
                diagnostic.Subject, CompositionIssueSeverity.Warning))])));
    }

    public ValueTask<RuleRunSourceResult<ImmutableDictionary<string, RuleRunSnapshot>>> BindAsync(RuleRunRequest request, RuleRunDeclaration rule, CancellationToken token)
    {
        return BoundaryAsync("bind", async () =>
        {
            if (rule.Handle is not IcRunHandle resolved)
            {
                return Block<ImmutableDictionary<string, RuleRunSnapshot>>("rule.source.invalid-handle", rule.Id);
            }
            Dictionary<string, string> paths = resolved.Saved?.Inputs.ToDictionary(static input => input.Id,
                input => Path.GetFullPath(input.File, Path.GetDirectoryName(resolved.SourcePath!)!), StringComparer.Ordinal) ?? [];
            foreach ((string slot, string path) in request.Inputs)
            {
                if (!resolved.Selection.Plan.UsesInputs.Contains(slot, StringComparer.Ordinal))
                {
                    return Block<ImmutableDictionary<string, RuleRunSnapshot>>("rule.input.undeclared", slot);
                }
                paths[slot] = path;
            }
            ImmutableDictionary<string, RuleRunSnapshot>.Builder inputs = ImmutableDictionary.CreateBuilder<string, RuleRunSnapshot>(StringComparer.Ordinal);
            foreach ((string slot, string path) in paths.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(path)) { return Block<ImmutableDictionary<string, RuleRunSnapshot>>("rule.input.empty", slot); }
                SelectedFileContentInspection inspected = await inspector.InspectAsync(path, int.MaxValue, token).ConfigureAwait(false);
                if (inspected.AcceptedBytes is not { } bytes) { return Block<ImmutableDictionary<string, RuleRunSnapshot>>("rule.input.snapshot-required", slot); }
                inputs.Add(slot, new RuleRunSnapshot(Path.GetFullPath(path), [.. bytes.Span], inspected.FileStamp.Sha256));
            }
            return Ok(inputs.ToImmutable());
        });
    }

    public ValueTask<RuleRunSourceResult<RuleRunPreparation>> PrepareAsync(RuleRunRequest request, RuleRunDeclaration rule,
        ImmutableDictionary<string, RuleRunSnapshot> inputs, CancellationToken token)
    {
        return BoundaryAsync("admission", async () =>
        {
            if (rule.Handle is not IcRunHandle resolved)
            {
                return Block<RuleRunPreparation>("rule.source.invalid-handle", rule.Id);
            }
            IcRuleSelection selection = resolved.Selection;
            ImmutableDictionary<string, IcFactValue>.Builder facts = selection.Facts.ToBuilder();
            foreach ((string id, RuleValue value) in request.Options)
            {
                bool setting = selection.Plan.Settings.Any(item => item.Id == id);
                bool option = selection.Plan.OptionDefaults.Any(item => item.Id == id);
                if (!setting && !option && resolved.Saved is null &&
                    IcRuleSelector.DeclaredFacts(selection.Binding, catalog.Rules[selection.Binding.RuleId]).Contains(id)) { continue; }
                if (setting == option) { return Block<RuleRunPreparation>("rule.option.undeclared", id); }
                facts[(setting ? "setting." : "option.") + id] = Fact(value);
            }
            foreach (IcSetting option in selection.Plan.OptionDefaults)
            {
                IcRuleSelector.ApplySetting(facts, option, "option.", selection.Plan.Mark);
            }
            // Options cannot silently select a different layout after binding.
            foreach (IcSetting setting in selection.Plan.Settings)
            {
                IcRuleSelector.ApplySetting(facts, setting, "setting.", selection.Plan.Mark);
            }
            selection = selection with
            {
                Facts = facts.ToImmutable(),
                Plan = resolved.Saved is null ? selection.Plan : IcRuleSelector.ResolveInitializer(selection.Plan, facts),
            };
            IcRuleRuntimeContext? runtime = resolved.Saved is null && admitBuiltIn is not null
                ? await admitBuiltIn(request, inputs, selection, token).ConfigureAwait(false) : null;
            if (request.FooterIntent is not null)
            {
                if (runtime is null)
                {
                    return Block<RuleRunPreparation>("rule.vendor-footer.host-admission-required", selection.Binding.Id);
                }
                if (FooterRouteId(runtime) is not { } routeId)
                {
                    return Block<RuleRunPreparation>("rule.vendor-footer.route-identity-mismatch", selection.Binding.Id);
                }
                runtime = BindVendorFooter(request, selection, runtime, routeId);
            }
            IcRuleCompileRequest compilation = runtime?.Compilation ?? new IcRuleCompileRequest(
                [.. inputs.Select(static pair => new IcResolvedInput(pair.Key, pair.Key, pair.Value.Bytes.Length))], [], []);
            IcRunHandle handle = resolved with { Selection = selection, Compilation = compilation };
            long? count = selection.Facts.TryGetValue("ic-count", out IcFactValue? countFact)
                ? IcRuleSelector.ParseInteger(countFact) : null;
            return Ok(new RuleRunPreparation(handle,
                resolved.Saved?.IcId ?? ((RuleReference.BuiltIn)request.Rule).IcId,
                selection.Plan.Kind, selection.Binding.Id, selection.Layout.Id, count,
                Naming(selection.Naming),
                [.. compilation.Inputs.Select(static input => new RuleRunSlot(input.BindingId, input.SlotId, input.Length))],
                selection.Layout.Integrity.FirstOrDefault(static item => item.Kind == "unknown")?.Id,
                selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post).Any(static step => step.Kind == IcStepKind.Integrity),
                runtime is null ? null : new RuleRunHostAdmission(runtime.Request, runtime.Processor,
                    runtime.Confirmations, runtime.BindingId, runtime.LayoutId))
            {
                Scripts = resolved.Saved is { } saved ? ScriptDeclarations(saved) : null,
            });
        });
    }

    private static RuleRunDeclaration Declaration(IcRunHandle handle)
    {
        return new RuleRunDeclaration(handle.Saved?.RuleId ?? handle.Selection.Binding.Id,
            handle, handle.Saved is not null, handle.SourcePath, handle.Notices);
    }

    private static RuleRunNaming Naming(IcNaming naming)
    {
        return new RuleRunNaming(naming.Id, naming.Template, naming.Locked,
            [.. naming.Tokens.Select(static token => new RuleRunNamingToken(token.Id, token.Fact,
                token.Formatter, token.FromFields is not null, token.MissingText))]);
    }

    private static IcFactValue Fact(RuleValue value)
    {
        return value switch
        {
            RuleValue.Text text => IcFactValue.String(text.Value),
            RuleValue.Number integer => IcFactValue.Integer(integer.Value),
            RuleValue.Flag boolean => IcFactValue.Boolean(boolean.Value),
            _ => throw new ArgumentException("Undefined scalar kind.", nameof(value)),
        };
    }

    private static RuleRunSourceResult<T> SavedBlock<T>(ImmutableArray<SavedRuleDiagnostic> diagnostics) where T : class
    {
        SavedRuleDiagnostic? issue = diagnostics.FirstOrDefault(static item => item.Severity == SavedRuleDiagnosticSeverity.Error);
        return Block<T>("rule.saved." + issue?.Code.ToString(), issue?.Subject ?? "rule");
    }

    private static RuleRunSourceResult<T> Ok<T>(T value) where T : class
    {
        return new(value);
    }

    private static RuleRunSourceResult<T> Block<T>(string code, string subject) where T : class
    {
        return new(null, code, subject);
    }

    private static async ValueTask<RuleRunSourceResult<T>> BoundaryAsync<T>(string stage,
        Func<ValueTask<RuleRunSourceResult<T>>> operation) where T : class
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (SelectedFileSizeLimitExceededException)
        {
            return Block<T>("rule.input.too-large", stage);
        }
        catch (SelectedFileChangedDuringInspectionException)
        {
            return Block<T>(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, stage);
        }
        catch (IcBindingException error)
        {
            return Block<T>("rule.declaration." + error.Error.Code.ToString(), error.Error.Subject ?? stage);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
        {
            // Preserve a typed infrastructure category; Application decides the terminal outcome.
            return new(null, "rule." + stage + ".failed", stage, IsFailure: true);
        }
    }
}
