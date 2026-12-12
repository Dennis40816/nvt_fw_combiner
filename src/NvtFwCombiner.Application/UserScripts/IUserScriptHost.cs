// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Executes one approved user script on staged copies and audits its changes.</summary>
public interface IUserScriptHost
{
    /// <summary>Returns a typed unusable, approval-required, or usable outcome without publishing an output file.</summary>
    ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken);
}
