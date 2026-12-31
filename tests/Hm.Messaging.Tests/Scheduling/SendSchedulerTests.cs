using System.Collections.Concurrent;
using System.Threading.Channels;
using Hm.Messaging.Internal;
using Hm.Messaging.Tests.Registration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hm.Messaging.Tests.Scheduling;

public sealed class SendSchedulerTests
{
    [Fact]
    public async Task ContinuousArrivalsDoNotStarveAnExistingCall()
    {
        var scheduler = new SendScheduler(1);
        var anchor = new Work(7);
        var pending = new Work(1);
        var calls = new List<Task<IReadOnlyList<OperationOutcome<int>>>> { scheduler.ScheduleAsync(anchor.Operations, Cancellation) };
        _ = await anchor.Started();
        calls.Add(scheduler.ScheduleAsync(pending.Operations, Cancellation));
        anchor.Release(0);
        Assert.Equal(1, await anchor.Started());
        for (int turn = 1; turn <= 5; turn++)
        {
            var arrival = new Work(1);
            calls.Add(scheduler.ScheduleAsync(arrival.Operations, Cancellation));
            anchor.Release(turn);
            _ = await pending.Started();
            pending.ReleaseAll();
            Assert.Equal(turn + 1, await anchor.Started());
            pending = arrival;
        }
        anchor.ReleaseAll();
        pending.ReleaseAll();
        await Wait(Task.WhenAll(calls));
    }

    [Fact]
    public async Task CancellationRacingAdmissionReleaseAndLimitUpdatesDoesNotLeakCapacityOrDuplicateWork()
    {
        var scheduler = new SendScheduler(3);
        for (int iteration = 0; iteration < 32; iteration++)
        {
            using var cancellation = new CancellationTokenSource();
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var invoked = new ConcurrentDictionary<int, int>();
            Func<CancellationToken, Task<int>>[] operations = [.. Enumerable.Range(0, 8).Select(index =>
                (Func<CancellationToken, Task<int>>)(ignoredToken => { _ = invoked.AddOrUpdate(index, 1, (_, count) => count + 1); return Task.FromResult(index); }))];
            var call = Task.Run(async () =>
            {
                await start.Task;
                try { _ = await scheduler.ScheduleAsync(operations, cancellation.Token); }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            }, Cancellation);
            var cancel = Task.Run(async () => { await start.Task; cancellation.Cancel(); }, Cancellation);
            var update = Task.Run(async () => { await start.Task; scheduler.UpdateConfiguration(1, SchedulingStrategy.RoundRobin); scheduler.UpdateConfiguration(3, SchedulingStrategy.RoundRobin); }, Cancellation);
            start.SetResult();
            await Wait(Task.WhenAll(call, cancel, update));
            Assert.All(invoked.Values, count => Assert.Equal(1, count));
            Assert.Equal(7, Assert.Single(await scheduler.ScheduleAsync([ignoredToken => Task.FromResult(7)], Cancellation)).Result);
            var capacityProbe = new Work(3);
            Task<IReadOnlyList<OperationOutcome<int>>> probe = scheduler.ScheduleAsync(capacityProbe.Operations, Cancellation);
            for (int slot = 0; slot < 3; slot++) { _ = await capacityProbe.Started(); }
            capacityProbe.ReleaseAll();
            await Wait(probe);
        }
    }

    [Fact]
    public async Task UnrequestedOperationCancellationIsAnOrdinaryFaultAndRequestedCancellationWinsOverFaults()
    {
        var scheduler = new SendScheduler(1);
        var original = new OperationCanceledException("Operation cancelled independently.");
        Task<IReadOnlyList<OperationOutcome<int>>> failed = scheduler.ScheduleAsync([ignoredToken => Task.FromException<int>(original)], Cancellation);
        Assert.Same(original, Assert.Single(Assert.Single(await failed).Exceptions));
        Assert.True(failed.IsCompletedSuccessfully);
        using var cancellation = new CancellationTokenSource();
        var work = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> group = scheduler.ScheduleAsync([ignoredToken => throw new InvalidOperationException("Failure before cancellation"), work.Operations[0]], cancellation.Token);
        _ = await work.Started();
        cancellation.Cancel();
        Assert.False(group.IsCompleted);
        work.ReleaseAll();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => group);
        Assert.True(group.IsCanceled);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private static Task Wait(Task task)
    {
        return task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(16)]
    [InlineData(32)]
    public async Task OneCallUsesEverySlotAndReleasesEachIndividually(int limit)
    {
        var scheduler = new SendScheduler(limit);
        var work = new Work(limit + 1);
        Task<IReadOnlyList<OperationOutcome<int>>> task = scheduler.ScheduleAsync(work.Operations, Cancellation);
        Assert.Equal(limit, scheduler.OccupiedCount);
        for (int i = 0; i < limit; i++) { _ = await work.Started(); }
        Assert.False(work.Starts.Reader.TryRead(out _));
        work.Release(0);
        Assert.Equal(limit, await work.Started());
        work.ReleaseAll();
        Assert.Equal(Enumerable.Range(0, limit + 1), (await task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation)).Select(outcome => outcome.Result));
    }

    [Fact]
    public async Task ResultTypesShareCapacityAndResultsRetainOperationOrder()
    {
        var scheduler = new SendScheduler(1);
        var work = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> first = scheduler.ScheduleAsync(work.Operations, Cancellation);
        _ = await work.Started();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<IReadOnlyList<OperationOutcome<string>>> second = scheduler.ScheduleAsync([token =>
        {
            Assert.Equal(Cancellation, token);
            entered.SetResult();
            return Task.FromResult("second");
        }], Cancellation);
        Assert.Equal(1, scheduler.OccupiedCount);
        Assert.False(entered.Task.IsCompleted);
        work.ReleaseAll();
        await Wait(first);
        Assert.Equal("second", Assert.Single(await second.WaitAsync(TimeSpan.FromSeconds(10), Cancellation)).Result);
    }

    [Fact]
    public async Task RoundRobinRequeuesAtTailAndAllowsLateAndUnequalCallsToProgress()
    {
        var scheduler = new SendScheduler(1);
        var a = new Work(4);
        var b = new Work(2);
        var c = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, Cancellation);
        Assert.Equal(0, await a.Started());
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Cancellation);
        Task<IReadOnlyList<OperationOutcome<int>>> tc = scheduler.ScheduleAsync(c.Operations, Cancellation);
        a.Release(0);
        Assert.Equal(1, await a.Started());
        a.Release(1);
        Assert.Equal(0, await b.Started());
        b.Release(0);
        Assert.Equal(0, await c.Started());
        c.Release(0);
        Assert.Equal(2, await a.Started());
        a.Release(2);
        Assert.Equal(1, await b.Started());
        b.Release(1);
        Assert.Equal(3, await a.Started());
        a.Release(3);
        await Wait(Task.WhenAll(ta, tb, tc));
    }

    [Theory]
    [InlineData(20, 5)]
    [InlineData(5, 0)]
    public async Task LatestLimitAppliesWithoutWaitingForIntermediateReduction(int latest, int additional)
    {
        var scheduler = new SendScheduler(15);
        var work = new Work(21);
        Task<IReadOnlyList<OperationOutcome<int>>> task = scheduler.ScheduleAsync(work.Operations, Cancellation);
        for (int i = 0; i < 15; i++) { _ = await work.Started(); }
        scheduler.UpdateConfiguration(10, SchedulingStrategy.RoundRobin);
        scheduler.UpdateConfiguration(latest, SchedulingStrategy.RoundRobin);
        Assert.Equal(15 + additional, scheduler.OccupiedCount);
        for (int i = 0; i < additional; i++) { _ = await work.Started(); }
        Assert.False(work.Starts.Reader.TryRead(out _));
        work.ReleaseAll();
        await Wait(task);
    }

    [Fact]
    public async Task ReductionPreventsAdmissionUntilOccupiedFallsBelowLatestLimit()
    {
        var scheduler = new SendScheduler(3);
        Task<int>? lastActive = null;
        var order = new ConcurrentQueue<bool>();
        var work = new Work(5, index =>
        {
            if (index >= 3) { order.Enqueue(lastActive?.IsCompleted == true); }
        });
        Task<IReadOnlyList<OperationOutcome<int>>> task = scheduler.ScheduleAsync(work.Operations, Cancellation);
        for (int i = 0; i < 3; i++) { _ = await work.Started(); }
        lastActive = work.Completion(2);
        scheduler.UpdateConfiguration(1, SchedulingStrategy.RoundRobin);
        Assert.Equal(3, scheduler.OccupiedCount);
        work.Release(0);
        work.Release(1);
        await Wait(Task.WhenAll(work.Completion(0), work.Completion(1)));
        Assert.False(work.Starts.Reader.TryRead(out _));
        work.Release(2);
        Assert.Equal(3, await work.Started());
        work.ReleaseAll();
        await Wait(task);
        Assert.Equal(2, order.Count);
        Assert.All(order, valid => Assert.True(valid, "A pending operation started before the last retained slot terminated."));
    }

    [Fact]
    public async Task SynchronousAndAsynchronousFaultsDrainTheCallAndPreserveEveryOriginalFault()
    {
        var scheduler = new SendScheduler(2);
        var synchronous = new InvalidOperationException("Synchronous failure");
        var asynchronous = new ArgumentException("Asynchronous failure");
        var gate = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> failed = scheduler.ScheduleAsync([
            ignoredToken => throw synchronous,
            ignoredToken => Task.FromException<int>(asynchronous),
            gate.Operations[0]
        ], Cancellation);
        _ = await gate.Started();
        Assert.False(failed.IsCompleted);
        gate.ReleaseAll();
        IReadOnlyList<OperationOutcome<int>> outcomes = await failed;
        Assert.Same(synchronous, Assert.Single(outcomes[0].Exceptions));
        Assert.Same(asynchronous, Assert.Single(outcomes[1].Exceptions));
        Assert.Equal(0, outcomes[2].Result);
        Assert.Equal(9, Assert.Single(await scheduler.ScheduleAsync([ignoredToken => Task.FromResult(9)], Cancellation)).Result);
    }

    [Fact]
    public async Task CancellationRemovesPendingWorkButKeepsNoncooperativeActiveSlotUntilTermination()
    {
        var scheduler = new SendScheduler(1);
        using var cancellation = new CancellationTokenSource();
        var active = new Work(2);
        Task<IReadOnlyList<OperationOutcome<int>>> cancelled = scheduler.ScheduleAsync(active.Operations, cancellation.Token);
        _ = await active.Started();
        cancellation.Cancel();
        var other = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> unrelated = scheduler.ScheduleAsync(other.Operations, Cancellation);
        Assert.False(cancelled.IsCompleted);
        Assert.Equal(1, scheduler.OccupiedCount);
        Assert.False(other.Starts.Reader.TryRead(out _));
        active.Release(0);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        Assert.Equal(0, await other.Started());
        Assert.Equal(1, scheduler.OccupiedCount);
        Assert.False(active.Starts.Reader.TryRead(out _));
        other.ReleaseAll();
        await Wait(unrelated);
    }

    [Fact]
    public async Task PrecancelledAndWaitingCallsStartNoOperations()
    {
        var scheduler = new SendScheduler(1);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        int calls = 0;
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scheduler.ScheduleAsync([ignoredToken =>
        {
            _ = Interlocked.Increment(ref calls);
            return Task.FromResult(0);
        }], cancellation.Token));
        var work = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> first = scheduler.ScheduleAsync(work.Operations, Cancellation);
        _ = await work.Started();
        using var waiting = new CancellationTokenSource();
        Task<IReadOnlyList<OperationOutcome<int>>> pending = scheduler.ScheduleAsync([ignoredToken => { calls++; return Task.FromResult(0); }], waiting.Token);
        waiting.Cancel();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(0, calls);
        work.ReleaseAll();
        await Wait(first);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedAndLinkedTokensCancelOnlyTheirOwnCalls(bool linked)
    {
        var scheduler = new SendScheduler(3);
        using var shared = new CancellationTokenSource();
        using var child = CancellationTokenSource.CreateLinkedTokenSource(shared.Token);
        var a = new Work(1);
        var b = new Work(1);
        var other = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, shared.Token);
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, linked ? child.Token : shared.Token);
        Task<IReadOnlyList<OperationOutcome<int>>> tc = scheduler.ScheduleAsync(other.Operations, Cancellation);
        _ = await a.Started(); _ = await b.Started(); _ = await other.Started();
        shared.Cancel();
        a.ReleaseAll(); b.ReleaseAll();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ta);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tb);
        Assert.False(tc.IsCompleted);
        other.ReleaseAll();
        await Wait(tc);
    }

    [Fact]
    public async Task ConfigurationIncreaseDoesNotInvokeConsumerCodeOnMonitorStackAndContainersAreIndependent()
    {
        using var configuration = new ConfigurationFixture("1");
        (ServiceProvider? container, SendScheduler scheduler) = configuration.Resolve();
        using (container)
        {
            var work = new Work(1);
            Task<IReadOnlyList<OperationOutcome<int>>> first = scheduler.ScheduleAsync(work.Operations, Cancellation);
            _ = await work.Started();
            var reentered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<IReadOnlyList<OperationOutcome<int>>> second = scheduler.ScheduleAsync([ignoredToken =>
            {
                configuration.Change("3");
                reentered.SetResult();
                return Task.FromResult(1);
            }], Cancellation);
            configuration.Change("2");
            await Wait(reentered.Task);
            Assert.Equal(3, scheduler.Limit);
            configuration.Change("invalid");
            Assert.Equal(3, scheduler.Limit);
            work.ReleaseAll();
            await Wait(Task.WhenAll(first, second));
        }
        var independent = new SendScheduler(1);
        Assert.Equal(1, independent.Limit);
    }

    internal sealed class Work
    {
        private readonly TaskCompletionSource[] release;
        private readonly Task<int>?[] executions;
        internal readonly Channel<int> Starts = Channel.CreateUnbounded<int>();
        internal Func<CancellationToken, Task<int>>[] Operations { get; }
        internal Work(int count, Action<int>? onStart = null)
        {
            release = [.. Enumerable.Range(0, count).Select(ignoredToken => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))];
            executions = new Task<int>?[count];
            Operations = [.. Enumerable.Range(0, count).Select(index => (Func<CancellationToken, Task<int>>)(ignoredToken =>
            {
                Cancellation.ThrowIfCancellationRequested();
                Task<int> execution = ExecuteAsync(index);
                Volatile.Write(ref executions[index], execution);
                onStart?.Invoke(index);
                _ = Starts.Writer.TryWrite(index);
                return execution;
            }))];
        }

        private async Task<int> ExecuteAsync(int index)
        {
            await release[index].Task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
            return index;
        }

        internal Task<int> Completion(int index)
        {
            return Volatile.Read(ref executions[index]) ?? throw new InvalidOperationException("The operation has not started.");
        }
        internal async Task<int> Started()
        {
            return await Starts.Reader.ReadAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        }

        internal void Release(int index)
        {
            _ = release[index].TrySetResult();
        }

        internal void ReleaseAll() { foreach (TaskCompletionSource item in release) { _ = item.TrySetResult(); } }
    }
}
