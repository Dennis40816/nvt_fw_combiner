// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Rule-run integration reuses the script host lane's linked fake runner.</summary>
public sealed partial class UserScriptHostTests
{
    private sealed record RuleFixture(RuleRunApplicationStages Stages, TimeProvider Clock, RuleRunRequest Request, SavedRuleDocument Document,
        UserScriptIdentity Pre, UserScriptIdentity Post, UserScriptIdentity Global, UserScriptIdentity Skipped,
        IcRuleRunAdapter Adapter, UserScriptApprovalStore Approvals)
    {
        public RuleRunService CreateService()
        {
            return new(Stages, Clock);
        }
    }

    private static async Task<RuleFixture> RuleAsync(TempWorkspace workspace, IExternalProcessRunner runner,
        bool localScripts = true, bool globalScripts = true, bool allow = true, IcRuleCatalog? supplied = null,
        Func<string, string?>? findExecutable = null, Func<Guid>? createRunNonce = null,
        Func<IUserScriptHost, IUserScriptHost>? decorateHost = null,
        Func<IcRuleRunAdapter, IRuleRunSource>? decorateSource = null, string? globalScriptPath = null,
        UserScriptExecutionSettings? scriptSettings = null)
    {
        ManualTimeProvider clock = new();
        UserScriptLibrary library = new(workspace.PathFor("user"), clock);
        UserScriptApprovalStore approvals = new(workspace.PathFor("user"), clock);
        UserScriptIdentity pre = await ImportRuleScriptAsync(workspace, library, "pre.py");
        UserScriptIdentity post = await ImportRuleScriptAsync(workspace, library, "post.py");
        UserScriptIdentity global = globalScriptPath is null
            ? await ImportRuleScriptAsync(workspace, library, "global.py")
            : Assert.IsType<UserScriptIdentity>((await library.ImportAsync("global.py", globalScriptPath,
                TestContext.Current.CancellationToken)).Identity);
        UserScriptIdentity skipped = await ImportRuleScriptAsync(workspace, library, "skipped.py");
        SavedRuleDocument document = new(1, "script-rule", "SYNTHETIC-IC", "flash", "synthetic-base", null, [],
            [new SavedRuleInput("source", "input.bin")], [], [MappingStep()], [])
        {
            SkippedGlobalScripts = globalScripts ? [new SavedRuleSkippedScript(skipped.Name, skipped.Sha256)] : [],
        };
        if (localScripts)
        {
            document = document with { Pre = [RuleScript(pre, "pre", "source")], Post = [RuleScript(post, "post")] };
        }
        _ = workspace.Write("input.bin", [1]);
        string text = Assert.IsType<string>(SavedRuleWriter.Write(document, SavedRuleScope.UserRule).Value);
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(text));
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        IcRuleCatalog catalog = supplied ?? RuleCatalog();
        ImmutableArray<UserScriptSequenceStep> globals = scriptSettings?.Globals ??
            (globalScripts ? [SequenceScript(global), SequenceScript(skipped)] : []);
        IcRuleRunAdapter adapter = new(catalog, SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value!,
            [], new LocalFileStore(), new FileContentSnapshotInspector([workspace.Root]), globalScripts: globals, createRunNonce: createRunNonce);
        StagedExternalProcessorHost host = new(workspace.PathFor("staging"), runner,
            new UserScriptProcessorAdapter(approvals, new(), new(false, findExecutable ?? (_ => workspace.PathFor("interpreter"))), clock));
        if (scriptSettings is not null)
        {
            host = host.CreateUserScriptExecutionHost(scriptSettings, approvals, clock,
                new UserScriptInterpreterResolver(false, findExecutable ?? workspace.PathFor));
        }
        RuleRunApplicationStages stages = new(decorateSource is null ? adapter : decorateSource(adapter),
            new FileContentSnapshotInspector([workspace.Root]), new ProtectedCompositionDestinationProvider(), clock,
            new SavedRunCheckPolicy(), new UserScriptSequence(decorateHost is null ? host : decorateHost(host), library, approvals));
        RuleRunRequest request = new(new RuleReference.SavedFile(path), [], [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")))
        {
            AllowedScriptHashes = allow ? ImmutableHashSet.Create(pre.Sha256, post.Sha256, global.Sha256) : [],
        };
        return new(stages, clock, request, document, pre, post, global, skipped, adapter, approvals);
    }

    private static async Task<UserScriptIdentity> ImportRuleScriptAsync(TempWorkspace workspace, UserScriptLibrary library, string name)
    {
        string path = workspace.Write(name, Encoding.UTF8.GetBytes("# " + name + "\n"));
        return Assert.IsType<UserScriptIdentity>((await library.ImportAsync(name, path, TestContext.Current.CancellationToken)).Identity);
    }

    private static SavedRuleStep.Script RuleScript(UserScriptIdentity identity, string phase, string? input = null)
    {
        return new(identity.Name, []) { Phase = phase, Sha256 = identity.Sha256, Language = "python", InputSlot = input };
    }

    private static UserScriptSequenceStep SequenceScript(UserScriptIdentity identity)
    {
        using System.Text.Json.JsonDocument parameters = System.Text.Json.JsonDocument.Parse("{}");
        return new(identity, UserScriptLanguage.Python, parameters.RootElement);
    }

    private static SavedRuleStep.BuiltIn MappingStep()
    {
        SourceMark mark = new(1, 1);
        return new(new IcStep(IcStepKind.Transform, "mapping", new IcWhen([]), OverlapPolicy.ReplaceExisting, mark)
        {
            From = new IcEndpoint.Region("source", "source-data", 0, 1, mark),
            To = new IcEndpoint.Region("output-image", "flash", 0, 1, mark),
            Encoding = "u8",
            Addend = 0,
        });
    }

    private static IcRuleCatalog RuleCatalog()
    {
        IcRuleCatalog catalog = RuleRunSavedRuleTests.Catalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcLayout layout = ic.Layouts["flash"];
        IcRegion output = layout.Regions["flash"] with { Access = "whole" };
        IcRegion input = output with { Id = "source-data", Space = "source", Range = new ByteRange(0, 1), Origin = "input" };
        layout = layout with { Regions = layout.Regions.SetItem(output.Id, output).Add(input.Id, input) };
        return catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }) };
    }

    private static async ValueTask IncrementWorkAsync(ExternalProcessStartInfo command, CancellationToken token)
    {
        string path = Path.Combine(command.WorkingDirectory, "work.bin");
        byte[] bytes = await ReadBytesAsync(path, token);
        bytes[0]++;
        await WriteBytesAsync(path, bytes, token);
    }
}
