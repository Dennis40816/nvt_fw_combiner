// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.TestSupport;

/// <summary>Shared observer isolation for copyable port fakes; it has no production registration.</summary>
public static class TestEventPublisher
{
    /// <summary>Calls each captured observer once; one synthetic observer failure cannot prevent the others.</summary>
    public static void Publish(Delegate? handlers, object sender, object arguments)
    {
        UiPortEventPublisher.Publish(handlers, sender, arguments);
    }
}
