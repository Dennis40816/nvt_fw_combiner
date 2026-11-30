// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Reusable C1 behavior; real adapters supply a fixture driver for the same source transactions.</summary>
public abstract class IcFileStateContractTests
{
    /// <summary>Creates the requested fixture using the adapter under test.</summary>
    protected abstract IIcFileStateSession Create(UiPortSample sample);
    /// <summary>Arranges a reload result behind the adapter's source boundary.</summary>
    protected abstract void QueueReload(IIcFileStateSession session, IcFileStateSnapshot snapshot);

    /// <summary>Collections retain empty and long-list semantics without paging or truncation.</summary>
    [Theory]
    [InlineData(UiPortSample.Normal, 2)]
    [InlineData(UiPortSample.Empty, 0)]
    [InlineData(UiPortSample.LongList, 500)]
    public void QueryReturnsAllRows(UiPortSample sample, int count)
    {
        IIcFileStateSession session = Create(sample);

        Assert.Equal(count, session.Current.Files.Length);
        Assert.Empty(session.Current.Problems);
        Assert.Same(session.Current, session.Current);
    }

    /// <summary>Provenance includes both typed values and the exact override location.</summary>
    [Fact]
    public void ModifiedValueRetainsCompleteOrigin()
    {
        IIcFileStateSession session = Create(UiPortSample.Normal);

        Assert.False(session.Current.Files[0].IsUserModified);
        Assert.Equal(new IcFileValueChange("size", IcFileOrigin.Override,
            new IcFileLocation("overrides/demo.yaml", 7, 3),
            new RuleValue.Number(4096), new RuleValue.Number(8192)),
            Assert.Single(session.Current.Files[1].Changes));
        Assert.True(session.Current.Files[1].IsUserModified);
    }

    /// <summary>Invalid source batches preserve every last-good file while publishing located problems.</summary>
    [Theory]
    [InlineData("ic.change.SourceValidation")]
    [InlineData("ic.change.InvalidPath")]
    [InlineData("ic.change.UserSchemaForbidden")]
    [InlineData("ic.change.OverrideOutsideUserFolder")]
    [InlineData("ic.change.UnsupportedSchemaVersion")]
    [InlineData("ic.change.UnknownId")]
    [InlineData("ic.change.WrongType")]
    [InlineData("ic.change.MissingReason")]
    [InlineData("ic.change.ForbiddenTarget")]
    [InlineData("ic.change.DuplicateTarget")]
    [InlineData("ic.change.AmbiguousSetting")]
    [InlineData("ic.change.MissingBaseHash")]
    [InlineData("ic.change.BaseChanged")]
    public async Task FailedReloadPreservesFilesAndLocatesProblem(string code)
    {
        IIcFileStateSession session = Create(UiPortSample.Normal);
        IcFileStateSnapshot previous = session.Current;
        IcFileLoadProblem problem = new(new IcFileLocation("overrides/demo.yaml", 4, 2), UiPortSamples.Message(code));
        QueueReload(session, previous with { Problems = [problem] });

        IcFileStateSnapshot reloaded = await session.ReloadAsync(CancellationToken.None);

        Assert.Equal(previous.Files, reloaded.Files);
        Assert.Equal(problem, Assert.Single(reloaded.Problems));
        Assert.Same(reloaded, session.Current);
    }

    /// <summary>One adopted snapshot produces one notification after Current changes.</summary>
    [Fact]
    public async Task ReloadPublishesOnceAfterAdoptionAndIsolatesObservers()
    {
        IIcFileStateSession session = Create(UiPortSample.Empty);
        IcFileStateSnapshot? observed = null;
        IcFileStateSnapshot? currentDuringNotification = null;
        int notifications = 0;
        session.Changed += static (_, _) => throw new InvalidOperationException("Synthetic observer failure.");
        session.Changed += (_, snapshot) =>
        {
            observed = snapshot;
            notifications++;
            currentDuringNotification = session.Current;
        };
        QueueReload(session, UiPortSamples.State(UiPortSample.Normal));
        Assert.Empty(session.Current.Files);

        IcFileStateSnapshot adopted = await session.ReloadAsync(CancellationToken.None);
        _ = await session.ReloadAsync(CancellationToken.None);

        Assert.Equal(1, notifications);
        Assert.Same(adopted, observed);
        Assert.Same(adopted, currentDuringNotification);
    }
}

/// <summary>Executes the reusable C1 contract against the copyable fake.</summary>
public sealed class FakeIcFileStateContractTests : IcFileStateContractTests
{
    /// <inheritdoc />
    protected override IIcFileStateSession Create(UiPortSample sample)
    {
        return new FakeIcFileStateSession(sample);
    }

    /// <inheritdoc />
    protected override void QueueReload(IIcFileStateSession session, IcFileStateSnapshot snapshot)
    {
        Assert.IsType<FakeIcFileStateSession>(session).QueueReload(snapshot);
    }
}
