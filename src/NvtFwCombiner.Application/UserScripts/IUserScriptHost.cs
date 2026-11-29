// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Executes an approved user script through the shared staged external processor host.</summary>
public interface IUserScriptHost
{
    /// <summary>Returns a typed unusable, approval-required, or usable outcome without publishing an output file.</summary>
    ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken);
}

/// <summary>Persists explicit user approval of script content. The executor only queries this port.</summary>
public interface IUserScriptApprovalStore
{
    /// <summary>True only when the exact normalized SHA-256 has already been explicitly approved.</summary>
    ValueTask<bool> IsApprovedAsync(string sha256, CancellationToken cancellationToken);

    /// <summary>Records a user approval; never called implicitly by script execution.</summary>
    ValueTask ApproveAsync(string sha256, CancellationToken cancellationToken);
}
