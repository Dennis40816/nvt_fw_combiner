// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.RuleRun;

// The switch must supply this from AcceptedSessionCompositionExecution admission,
// including the captured processor lease. A compiler observation grants no support.
internal sealed record IcRuleRuntimeContext(
    CompositionRunRequest Request, IcRuleCompileRequest Compilation,
    IExternalProcessor? Processor, ImmutableArray<RuleRunConfirmation> Confirmations, string BindingId, string LayoutId);

internal sealed record ResolvedIcRunRule(
    IcRuleSelection Selection, SavedRuleDocument? Saved, string? SourcePath,
    ImmutableArray<CompositionIssue> Notices) : ResolvedRunRule(Saved?.RuleId ?? Selection.Binding.Id);

internal sealed record IcRunAuthority(
    IcRuleSelection Selection, IcRuleCompileRequest Compilation,
    IcRuleRuntimeContext? Runtime, CompositionRunService? Runner,
    CompositionRunService.BoundInputs? BuiltInInputs) : RuleRunAuthority;

// Deliberately internal and unregistered. This is the only adapter that knows
// both IC-rule lowering and the staged host. Neither callers nor rules supply an
// executable path. The accepted-session bridge is deleted after IC declarations
// own all admission/metadata/processor facts and route parity gates pass.
internal sealed partial class IcRuleRunAdapter(
    IcRuleCatalog catalog, SavedRuleIdHistory history,
    ImmutableDictionary<string, string> contentHashes,
    ILocalFileStore files, ISelectedFileContentInspector inspector, TimeProvider clock,
    Func<RuleRunContext, BoundRunRule, IcRuleSelection, CancellationToken,
        ValueTask<IcRuleRuntimeContext?>>? admitBuiltIn = null) : IRuleRunStages
{
    public ValueTask<RuleRunStageResult<ResolvedRunRule>> ResolveAsync(RuleRunContext context, CancellationToken token)
    {
        return BoundaryAsync(context, "resolve", async () =>
        {
            token.ThrowIfCancellationRequested();
            if (context.Request.Rule is RuleReference.BuiltIn builtIn)
            {
                return ResolveBuiltIn(context, builtIn);
            }
            if (context.Request.Rule is not RuleReference.SavedFile source || string.IsNullOrWhiteSpace(source.Path))
            {
                return Block<ResolvedRunRule>(context, "rule.reference.invalid", "rule");
            }
            string path = Path.GetFullPath(source.Path);
            string text = await files.ReadTextAsync(path, 1_048_576, token).ConfigureAwait(false);
            SavedRuleResult<SavedRuleDocument> parsed = SavedRuleReader.Read(text, SavedRuleScope.UserRule);
            if (parsed.Value is not { } document || !parsed.Succeeded)
            {
                return SavedBlock<ResolvedRunRule>(context, parsed.Diagnostics);
            }
            SavedRuleResult<BoundSavedRule> bound = SavedRuleBinder.Bind(document, catalog, history, contentHashes, SavedRuleScope.UserRule);
            return bound.Value is { } saved && bound.Succeeded
                ? ResolveSaved(context, saved, path, bound.Diagnostics)
                : SavedBlock<ResolvedRunRule>(context, bound.Diagnostics);
        });
    }

    private RuleRunStageResult<ResolvedRunRule> ResolveSaved(
        RuleRunContext context, BoundSavedRule saved, string path, ImmutableArray<SavedRuleDiagnostic> diagnostics)
    {
        if (saved.Document.Pre.Concat(saved.Document.Steps).Concat(saved.Document.Post).Any(static step => step is SavedRuleStep.Script))
        {
            return Block<ResolvedRunRule>(context, "rule.script.not-supported", saved.Document.RuleId);
        }
        if (saved.BaseRuleId is null)
        {
            // v1 does not carry an initializer. Do not guess blank versus clone.
            return Block<ResolvedRunRule>(context, "rule.saved.initializer-required", saved.Document.RuleId);
        }
        IcRuleBinding[] bindings = [.. saved.Ic.Bindings.Values.Where(binding => binding.RuleId == saved.BaseRuleId &&
            binding.Plans.Any(link => link.LayoutId == saved.Layout.Id))];
        if (bindings.Length != 1)
        {
            return Block<ResolvedRunRule>(context, "rule.saved.base-ambiguous", saved.BaseRuleId);
        }
        ImmutableDictionary<string, IcFactValue> facts = saved.Document.Settings.ToImmutableDictionary(
            static setting => "setting." + setting.Id, static setting => setting.Value, StringComparer.Ordinal);
        IcPlanBinding[] links = [.. bindings[0].Plans.Where(link => link.LayoutId == saved.Layout.Id)];
        if (links.Length != 1)
        {
            return Block<ResolvedRunRule>(context, "rule.saved.base-ambiguous", saved.BaseRuleId);
        }
        IcRule parent = catalog.Rules[saved.BaseRuleId];
        IcRuleSelection basis = new(saved.Ic, bindings[0], saved.Layout, parent.Plans[links[0].PlanId],
            parent.Naming[links[0].NamingId], facts);
        return Ok<ResolvedRunRule>(context, new ResolvedIcRunRule(SavedRuleBinder.PrepareRunSelection(saved, basis), saved.Document with { IcId = saved.IcId }, path,
            [.. diagnostics.Select(static diagnostic => new CompositionIssue("rule.saved.notice", diagnostic.Code.ToString(),
                diagnostic.Subject, CompositionIssueSeverity.Warning))]));
    }

    public ValueTask<RuleRunStageResult<BoundRunRule>> BindAsync(RuleRunContext context, ResolvedRunRule rule, CancellationToken token)
    {
        return BoundaryAsync(context, "bind", async () =>
        {
            ResolvedIcRunRule resolved = (ResolvedIcRunRule)rule;
            Dictionary<string, string> paths = resolved.Saved?.Inputs.ToDictionary(static input => input.Id,
                input => Path.GetFullPath(input.File, Path.GetDirectoryName(resolved.SourcePath!)!), StringComparer.Ordinal) ?? [];
            foreach ((string slot, string path) in context.Request.Inputs)
            {
                if (!resolved.Selection.Plan.UsesInputs.Contains(slot, StringComparer.Ordinal))
                {
                    return Block<BoundRunRule>(context, "rule.input.undeclared", slot);
                }
                paths[slot] = path;
            }
            ImmutableDictionary<string, RuleRunInput>.Builder inputs = ImmutableDictionary.CreateBuilder<string, RuleRunInput>(StringComparer.Ordinal);
            foreach ((string slot, string path) in paths.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(path)) { return Block<BoundRunRule>(context, "rule.input.empty", slot); }
                SelectedFileContentInspection inspected = await inspector.InspectAsync(path, int.MaxValue, token).ConfigureAwait(false);
                if (inspected.AcceptedBytes is not { } bytes) { return Block<BoundRunRule>(context, "rule.input.snapshot-required", slot); }
                inputs.Add(slot, new RuleRunInput(Path.GetFullPath(path), [.. bytes.Span], inspected.FileStamp));
            }
            return Ok(context, new BoundRunRule(resolved, inputs.ToImmutable()));
        });
    }

    public ValueTask<RuleRunStageResult<AdmittedRunRule>> AdmitAsync(RuleRunContext context, BoundRunRule bound, CancellationToken token)
    {
        return BoundaryAsync(context, "admission", async () =>
        {
            ResolvedIcRunRule resolved = (ResolvedIcRunRule)bound.Rule;
            IcRuleSelection selection = resolved.Selection;
            ImmutableDictionary<string, IcFactValue>.Builder facts = selection.Facts.ToBuilder();
            foreach ((string id, RuleValue value) in context.Request.Options)
            {
                bool setting = selection.Plan.Settings.Any(item => item.Id == id);
                bool option = selection.Plan.OptionDefaults.Any(item => item.Id == id);
                if (!setting && !option && resolved.Saved is null &&
                    IcRuleSelector.DeclaredFacts(selection.Binding, catalog.Rules[selection.Binding.RuleId]).Contains(id)) { continue; }
                if (setting == option) { return Block<AdmittedRunRule>(context, "rule.option.undeclared", id); }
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
            selection = selection with { Facts = facts.ToImmutable() };
            IcRuleRuntimeContext? runtime = resolved.Saved is null && admitBuiltIn is not null
                ? await admitBuiltIn(context, bound, selection, token).ConfigureAwait(false) : null;
            if (resolved.Saved is null && runtime is null)
            {
                return Block<AdmittedRunRule>(context, "rule.builtin.admission-required", resolved.Id);
            }
            IcRuleCompileRequest compilation = runtime?.Compilation ?? new IcRuleCompileRequest(
                [.. bound.Inputs.Select(static pair => new IcResolvedInput(pair.Key, pair.Key, pair.Value.Bytes.Length))], [], []);
            CompositionRunService? runner = null;
            CompositionRunService.BoundInputs? checkedInputs = null;
            if (runtime is not null)
            {
                RuleRunResult.Blocked? mismatch = ValidateRuntimeInputs(context, selection, bound, runtime);
                if (mismatch is not null) { return RuleRunStageResult<AdmittedRunRule>.Stop(context, mismatch); }
                OverlayArtifactReader reader = new(null, runtime.Compilation.Inputs.Select(input => KeyValuePair.Create(
                    runtime.Request.ArtifactBindings[input.BindingId].ArtifactId, bound.Inputs[input.SlotId].Bytes.ToArray()))
                    .GroupBy(static pair => pair.Key, StringComparer.Ordinal).Select(static group => group.First()));
                runner = new CompositionRunService(reader, new RunClock(clock), null, runtime.Processor);
                checkedInputs = await runner.ReadInputsAsync(runtime.Request, token).ConfigureAwait(false);
                if (checkedInputs.Issues.FirstOrDefault(static issue => issue.Severity == CompositionIssueSeverity.Error) is { } issue)
                {
                    return Block<AdmittedRunRule>(context, issue.Code, issue.OperationId ?? resolved.Id);
                }
            }
            return Ok(context, new AdmittedRunRule(bound, new IcRunAuthority(selection, compilation, runtime, runner, checkedInputs),
                runtime?.Confirmations ?? []));
        });
    }

    private static RuleRunResult.Blocked? ValidateRuntimeInputs(RuleRunContext context, IcRuleSelection selection,
        BoundRunRule bound, IcRuleRuntimeContext runtime)
    {
        CompiledComposition current = runtime.Request.CompiledComposition;
        if (context.Request.Rule is not RuleReference.BuiltIn reference ||
            current.V2Details.Provenance.Context.MemberId != reference.IcId || current.V2Details.ExperienceId != selection.Plan.Kind ||
            runtime.BindingId != selection.Binding.Id || runtime.LayoutId != selection.Layout.Id)
        {
            return new RuleRunResult.Blocked("rule.admission.route-mismatch", bound.Rule.Id);
        }
        if (current.V2Details.Provenance.Context is MapBoundV2CompilationContext map &&
            map.ResolvedMap.TopologySelection is { } topology && selection.Facts.TryGetValue("ic-count", out IcFactValue? count) &&
            IcRuleSelector.ParseInteger(count) != topology.ChipCount)
        {
            return new RuleRunResult.Blocked("rule.admission.topology-mismatch", bound.Rule.Id);
        }
        foreach (IcResolvedInput input in runtime.Compilation.Inputs)
        {
            if (!bound.Inputs.TryGetValue(input.SlotId, out RuleRunInput? snapshot) || snapshot.Bytes.Length != input.Length ||
                !runtime.Request.ArtifactBindings.TryGetValue(input.BindingId, out InputArtifactBinding? binding) ||
                binding.AcceptedContentStamp != snapshot.Stamp ||
                !string.Equals(Path.GetFullPath(binding.ArtifactId), snapshot.Path, StringComparison.OrdinalIgnoreCase))
            {
                return new RuleRunResult.Blocked("rule.admission.input-mismatch", input.SlotId);
            }
        }
        return null;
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

    private static RuleRunStageResult<T> SavedBlock<T>(RuleRunContext context, ImmutableArray<SavedRuleDiagnostic> diagnostics) where T : class
    {
        SavedRuleDiagnostic? issue = diagnostics.FirstOrDefault(static item => item.Severity == SavedRuleDiagnosticSeverity.Error);
        return Block<T>(context, "rule.saved." + issue?.Code.ToString(), issue?.Subject ?? "rule");
    }

    private static RuleRunStageResult<T> Ok<T>(RuleRunContext context, T value) where T : class
    {
        return RuleRunStageResult<T>.Success(context, value);
    }

    private static RuleRunStageResult<T> Block<T>(RuleRunContext context, string code, string subject) where T : class
    {
        return RuleRunStageResult<T>.Stop(context, new RuleRunResult.Blocked(code, subject));
    }

    private static async ValueTask<RuleRunStageResult<T>> BoundaryAsync<T>(RuleRunContext context, string stage,
        Func<ValueTask<RuleRunStageResult<T>>> operation) where T : class
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (SelectedFileSizeLimitExceededException)
        {
            return Block<T>(context, "rule.input.too-large", stage);
        }
        catch (SelectedFileChangedDuringInspectionException)
        {
            return Block<T>(context, CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, stage);
        }
        catch (IcBindingException error)
        {
            return Block<T>(context, "rule.declaration." + error.Error.Code.ToString(), error.Error.Subject ?? stage);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
        {
            // Infrastructure faults have one stable stage category. The exception
            // type/text is never used as user-data policy or a success fallback.
            return RuleRunStageResult<T>.Stop(context, new RuleRunResult.Failed("rule." + stage + ".failed", stage));
        }
    }

    private sealed class RunClock(TimeProvider time) : ISystemClock
    {
        public DateTimeOffset UtcNow => time.GetUtcNow();
    }
}
