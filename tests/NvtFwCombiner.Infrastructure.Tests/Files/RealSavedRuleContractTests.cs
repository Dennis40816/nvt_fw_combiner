// Copyright (c) 2026. All rights reserved.

using System.Runtime.CompilerServices;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.Tests.UiPorts;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Runs the unchanged fake contract against the real codec, binder and lifecycle.</summary>
public sealed class RealSavedRuleContractTests(SavedRuleStepFixture fixture)
    : SavedRuleContractTests, IClassFixture<SavedRuleStepFixture>
{
    // Each xUnit instance owns these fixture associations; the table synchronizes access.
    private readonly ConditionalWeakTable<ISavedRuleFileService, SavedRuleUiStorage> _storage = [];

    /// <inheritdoc />
    protected override ISavedRuleFileService Create(UiPortSample sample, SavedRuleFileStatus? refusal = null)
    {
        SavedRuleUiStorage storage = new(SavedRuleStepFixture.Document(UiPortSamples.Count(sample)), refusal);
        ISavedRuleFileService service = fixture.Create(storage);
        _storage.Add(service, storage);
        return service;
    }

    /// <inheritdoc />
    protected override void ChangeOnDisk(ISavedRuleFileService service, string text)
    {
        _storage.GetValue(service, static _ => throw new InvalidOperationException("Unknown test service."))
            .ChangeOnDisk(text);
    }
}
