// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Executes an approved user script through the shared staged external processor host.</summary>
public interface IUserScriptHost
{
    /// <summary>Returns a typed unusable, approval-required, or usable outcome without publishing an output file.</summary>
    ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken);
}
