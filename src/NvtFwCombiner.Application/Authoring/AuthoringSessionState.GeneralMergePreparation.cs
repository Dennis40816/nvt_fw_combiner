// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.Authoring;

public sealed partial class AuthoringSessionState
{
    /// <summary>Begins an isolated candidate and supersedes earlier Customized Merge preparation.</summary>
    internal AuthoringSessionState BeginGeneralMergePreparation()
    {
        lock (_transitionLock)
        {
            AuthoringSessionState candidate = new(WorkflowId)
            {
                _catalog = _catalog,
                _current = _current,
                _emptySessionRevision = _emptySessionRevision,
            };
            _generalMergePreparationIdentity = candidate._publicationIdentity;
            return candidate;
        }
    }

    /// <summary>Adopts the complete latest candidate only while its original live snapshot is current.</summary>
    internal AuthoringSessionTransitionResult TryAdoptGeneralMergePreparation(
        AuthoringSessionState candidate,
        ActiveSessionSnapshot? expected)
    {
        lock (_transitionLock)
        {
            // A newer request can begin without changing the live snapshot;
            // another session transition can change the snapshot without beginning a request.
            if (!ReferenceEquals(_generalMergePreparationIdentity, candidate._publicationIdentity) ||
                !ReferenceEquals(_current, expected))
            {
                return Failure(
                    AuthoringSessionIssueCodes.StalePublication,
                    "The Customized Merge preparation no longer owns the current authoring session.",
                    WorkflowId);
            }

            _catalog = candidate._catalog;
            Volatile.Write(ref _current, candidate._current);
            _generalMergePreparationIdentity = null;
            return new AuthoringSessionTransitionResult(_current, null);
        }
    }
}
