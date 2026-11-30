// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    public ValueTask<RuleRunSourceResult<RuleRunLoweredPlan>> CompileAsync(RuleRunHandle handle, CancellationToken token)
    {
        return BoundaryAsync("compile", () =>
        {
            token.ThrowIfCancellationRequested();
            if (handle is not IcRunHandle authority)
            {
                return ValueTask.FromResult(Block<RuleRunLoweredPlan>("rule.source.invalid-handle", "rule"));
            }
            if (authority.Compilation is not { } compilation)
            {
                return ValueTask.FromResult(Block<RuleRunLoweredPlan>("rule.compile.preparation-required", "rule"));
            }
            IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, authority.Selection, compilation);
            if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
            {
                return ValueTask.FromResult(Block<RuleRunLoweredPlan>("rule.compile." + failure.Error.Code.ToString(), failure.Error.Subject ?? "rule"));
            }
            IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
            return ValueTask.FromResult(Ok(new RuleRunLoweredPlan(compiled.Plan, compiled.Validations)));
        });
    }
}
