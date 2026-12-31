using System.Collections.Concurrent;
using Hm.Messaging.Internal;
using Xunit;
using Work = Hm.Messaging.Tests.Scheduling.SendSchedulerTests.Work;

namespace Hm.Messaging.Tests.Scheduling;

public sealed class SchedulingStrategyTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(SchedulingStrategy.RoundRobin)]
    [InlineData(SchedulingStrategy.Sequential)]
    public async Task OutcomesPreserveInputOrderSuccessesAndEveryOriginalFault(SchedulingStrategy strategy)
    {
        var scheduler = new SendScheduler(3, strategy);
        var first = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sync = new InvalidOperationException("Synchronous");
        var asynchronous = new ArgumentException("Asynchronous");
        var secondFault = new NotSupportedException("Second fault");
        var multiple = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        multiple.SetException([asynchronous, secondFault]);
        Task<IReadOnlyList<OperationOutcome<int>>> call = scheduler.ScheduleAsync([
            _ => first.Task, _ => throw sync, _ => multiple.Task, _ => Task.FromResult(42)], Token);
        first.SetResult(7);
        IReadOnlyList<OperationOutcome<int>> outcomes = await call.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(4, outcomes.Count);
        Assert.Equal(7, outcomes[0].Result);
        Assert.True(outcomes[0].IsSuccessful);
        Assert.Empty(outcomes[0].Exceptions);
        Assert.False(outcomes[1].IsSuccessful);
        Assert.Same(sync, Assert.Single(outcomes[1].Exceptions));
        Assert.Equal([asynchronous, secondFault], outcomes[2].Exceptions);
        Assert.Equal(42, outcomes[3].Result);
        _ = Assert.Throws<InvalidOperationException>(() => outcomes[1].Result);
        _ = Assert.Throws<NotSupportedException>(() => ((IList<OperationOutcome<int>>)outcomes).Clear());
        _ = Assert.Throws<NotSupportedException>(() => ((IList<Exception>)outcomes[2].Exceptions).Clear());
        Assert.Equal(0, scheduler.OccupiedCount);
    }

    [Fact]
    public async Task SequentialUsesEverySlotWithinOneCallAndWaitsForItsLastActiveOperation()
    {
        var scheduler = new SendScheduler(2, SchedulingStrategy.Sequential);
        var a = new Work(2);
        var b = new Work(2);
        var c = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, Token);
        _ = await a.Started(); _ = await a.Started();
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Token);
        Task<IReadOnlyList<OperationOutcome<int>>> tc = scheduler.ScheduleAsync(c.Operations, Token);
        a.Release(0);
        scheduler.UpdateConfiguration(3, SchedulingStrategy.Sequential);
        Assert.False(b.Starts.Reader.TryRead(out _));
        Assert.False(c.Starts.Reader.TryRead(out _));
        a.Release(1);
        _ = await b.Started(); _ = await b.Started();
        Assert.False(c.Starts.Reader.TryRead(out _));
        b.ReleaseAll();
        _ = await c.Started();
        c.ReleaseAll();
        _ = await Task.WhenAll(ta, tb, tc).WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Fact]
    public async Task SequentialFaultsDoNotBlockRemainingOperationsOrFollowingCalls()
    {
        var scheduler = new SendScheduler(1, SchedulingStrategy.Sequential);
        var a = new Work(1);
        var b = new Work(1);
        var fault = new InvalidOperationException("Original");
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync([_ => throw fault, a.Operations[0]], Token);
        _ = await a.Started();
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Token);
        Assert.False(b.Starts.Reader.TryRead(out _));
        a.ReleaseAll();
        _ = await b.Started();
        b.ReleaseAll();
        Assert.Same(fault, Assert.Single((await ta)[0].Exceptions));
        Assert.Equal(0, (await tb)[0].Result);
    }

    [Fact]
    public async Task TransitionToSequentialDrainsAdmissionsThenRestoresOriginalCallArrivalOrder()
    {
        var scheduler = new SendScheduler(1);
        var a = new Work(4);
        var b = new Work(2);
        var c = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, Token);
        _ = await a.Started();
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Token);
        a.Release(0); Assert.Equal(1, await a.Started());
        a.Release(1); Assert.Equal(0, await b.Started());
        scheduler.UpdateConfiguration(2, SchedulingStrategy.RoundRobin);
        Assert.Equal(2, await a.Started());
        scheduler.UpdateConfiguration(3, SchedulingStrategy.Sequential);
        Task<IReadOnlyList<OperationOutcome<int>>> tc = scheduler.ScheduleAsync(c.Operations, Token);
        Assert.Equal(2, scheduler.OccupiedCount);
        a.Release(2);
        Assert.False(a.Starts.Reader.TryRead(out _));
        Assert.False(c.Starts.Reader.TryRead(out _));
        b.Release(0);
        Assert.Equal(3, await a.Started());
        Assert.False(b.Starts.Reader.TryRead(out _));
        a.Release(3);
        Assert.Equal(1, await b.Started());
        Assert.False(c.Starts.Reader.TryRead(out _));
        b.Release(1); _ = await c.Started(); c.ReleaseAll();
        _ = await Task.WhenAll(ta, tb, tc).WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchingToRoundRobinImmediatelyAdmitsWithoutWaitingForActiveWork(bool reverseTransition)
    {
        var scheduler = new SendScheduler(1, reverseTransition ? SchedulingStrategy.RoundRobin : SchedulingStrategy.Sequential);
        var a = new Work(2);
        var b = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, Token);
        _ = await a.Started();
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Token);
        scheduler.UpdateConfiguration(2, SchedulingStrategy.Sequential);
        if (reverseTransition) { Assert.Equal(1, scheduler.OccupiedCount); }
        scheduler.UpdateConfiguration(3, SchedulingStrategy.RoundRobin);
        Assert.Equal(1, await a.Started());
        _ = await b.Started();
        Assert.False(ta.IsCompleted);
        Assert.Equal(3, scheduler.OccupiedCount);
        a.ReleaseAll(); b.ReleaseAll();
        _ = await Task.WhenAll(ta, tb).WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Fact]
    public async Task CancellationDuringRepeatedTransitionsRetainsActiveCapacityAndPreservesUnrelatedWork()
    {
        var scheduler = new SendScheduler(1);
        using var cancellation = new CancellationTokenSource();
        var a = new Work(3);
        var b = new Work(2);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, cancellation.Token);
        _ = await a.Started();
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Token);
        for (int i = 0; i < 8; i++)
        {
            scheduler.UpdateConfiguration(1, SchedulingStrategy.Sequential);
            scheduler.UpdateConfiguration(1, SchedulingStrategy.RoundRobin);
        }
        scheduler.UpdateConfiguration(3, SchedulingStrategy.Sequential);
        cancellation.Cancel();
        Assert.False(ta.IsCompleted);
        Assert.Equal(1, scheduler.OccupiedCount);
        Assert.False(b.Starts.Reader.TryRead(out _));
        a.ReleaseAll();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ta);
        _ = await b.Started(); _ = await b.Started();
        Assert.False(a.Starts.Reader.TryRead(out _));
        b.ReleaseAll(); _ = await tb;
        Assert.Equal(0, scheduler.OccupiedCount);
    }

    [Fact]
    public async Task ConcurrentSubmissionsAndConfigurationChangesNeverLoseOrDuplicateOperations()
    {
        var scheduler = new SendScheduler(3);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var invoked = new ConcurrentDictionary<int, int>();
        Task[] calls = [.. Enumerable.Range(0, 4).Select(call => Task.Run(async () =>
        {
            await start.Task;
            Func<CancellationToken, Task<int>>[] operations = [.. Enumerable.Range(0, 20).Select(index =>
                (Func<CancellationToken, Task<int>>)(ignoredToken =>
                {
                    _ = invoked.AddOrUpdate((call * 20) + index, 1, (_, count) => count + 1);
                    return Task.FromResult(index);
                }))];
            IReadOnlyList<OperationOutcome<int>> results = await scheduler.ScheduleAsync(operations, Token);
            Assert.Equal(Enumerable.Range(0, 20), results.Select(result => result.Result));
        }, Token))];
        var updates = Task.Run(async () =>
        {
            await start.Task;
            for (int i = 0; i < 32; i++) { scheduler.UpdateConfiguration((i % 3) + 1, i % 2 == 0 ? SchedulingStrategy.Sequential : SchedulingStrategy.RoundRobin); }
        }, Token);
        start.SetResult();
        await Task.WhenAll(calls.Append(updates)).WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal(80, invoked.Count);
        Assert.All(invoked.Values, count => Assert.Equal(1, count));
        Assert.Equal(0, scheduler.OccupiedCount);
    }
}
