// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        internal SourceEnvelopeExtent? Envelope { get; private set; }

        internal void AdmitSourceContracts()
        {
            Envelope = IcSourceContracts.ResolveEnvelope(selection, request);
        }

        private bool _sourceChecksLowered;

        // A runtime mapping request lowers these after postbuild admission. Compile calls this again
        // after the last step, so a plan without an integrity step keeps its source checks.
        internal void LowerSourceChecks()
        {
            if (_sourceChecksLowered)
            {
                return;
            }

            _sourceChecksLowered = true;
            IcSourceContracts.LowerChecks(selection, request, Validations);
        }
    }
}
