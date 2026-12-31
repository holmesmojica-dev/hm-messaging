using Hm.Messaging.Internal;
using Hm.Messaging.Tests.Registration;
using Xunit;
using Work = Hm.Messaging.Tests.Scheduling.SendSchedulerTests.Work;

namespace Hm.Messaging.Tests.Scheduling;

public sealed class SchedulerConfigurationTests
{
    [Fact]
    public async Task InvalidAndUnchangedReloadsPreserveActiveAndPendingOperations()
    {
        using var configuration = new ConfigurationFixture("1");
        (Microsoft.Extensions.DependencyInjection.ServiceProvider? container, SendScheduler? scheduler) = configuration.Resolve();
        using (container)
        {
            var work = new Work(2);
            Task<IReadOnlyList<OperationOutcome<int>>> call = scheduler.ScheduleAsync(work.Operations, Token);
            Assert.Equal(0, await work.Started());
            configuration.Change("invalid");
            configuration.Change("invalid");
            configuration.Change("1");
            configuration.Change("1");
            Assert.Equal(1, scheduler.Limit);
            Assert.Equal(1, scheduler.OccupiedCount);
            work.Release(0);
            Assert.Equal(1, await work.Started());
            Assert.Equal(1, scheduler.OccupiedCount);
            work.ReleaseAll();
            await Wait(call);
            Assert.Equal(0, scheduler.OccupiedCount);
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static Task Wait(Task task)
    {
        return task.WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Fact]
    public async Task IncreaseFromFiveToTenReservesExactlyFiveAdditionalOperations()
    {
        var scheduler = new SendScheduler(5);
        var work = new Work(11);
        Task<IReadOnlyList<OperationOutcome<int>>> call = scheduler.ScheduleAsync(work.Operations, Token);
        Assert.Equal(5, scheduler.OccupiedCount);
        for (int index = 0; index < 5; index++) { _ = await work.Started(); }
        scheduler.UpdateConfiguration(10, SchedulingStrategy.RoundRobin);
        Assert.Equal(10, scheduler.OccupiedCount);
        for (int index = 0; index < 5; index++) { _ = await work.Started(); }
        work.ReleaseAll();
        await Wait(call);
        Assert.Equal(0, scheduler.OccupiedCount);
    }

    [Fact]
    public async Task FifteenToTenDoesNotReplaceReleasedSlotsUntilOccupiedDropsBelowTen()
    {
        var scheduler = new SendScheduler(15);
        var active = new Work(15);
        Task<IReadOnlyList<OperationOutcome<int>>>[] calls = [.. active.Operations.Select(operation => scheduler.ScheduleAsync([operation], Token))];
        for (int index = 0; index < 15; index++) { _ = await active.Started(); }
        var pending = new Work(2);
        Task<IReadOnlyList<OperationOutcome<int>>> next = scheduler.ScheduleAsync(pending.Operations, Token);
        scheduler.UpdateConfiguration(10, SchedulingStrategy.RoundRobin);
        for (int index = 0; index < 5; index++) { active.Release(index); }
        await Wait(Task.WhenAll(calls.Take(5)));
        Assert.Equal(10, scheduler.OccupiedCount);
        active.Release(5);
        await Wait(calls[5]);
        Assert.Equal(0, await pending.Started());
        Assert.Equal(10, scheduler.OccupiedCount);
        active.ReleaseAll(); pending.ReleaseAll();
        await Wait(Task.WhenAll(calls.Append(next)));
    }

    [Fact]
    public async Task ConcurrentMonitorReloadCancellationAndReleaseRecoverCapacityAndPreserveLatestState()
    {
        using var configuration = new ConfigurationFixture("3");
        (Microsoft.Extensions.DependencyInjection.ServiceProvider? container, SendScheduler? scheduler) = configuration.Resolve();
        using (container)
        using (var cancellation = new CancellationTokenSource())
        {
            var work = new Work(12);
            Task<IReadOnlyList<OperationOutcome<int>>> call = scheduler.ScheduleAsync(work.Operations, cancellation.Token);
            for (int index = 0; index < 3; index++) { _ = await work.Started(); }
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var a = Task.Run(async () => { await start.Task; configuration.Change("2"); }, Token);
            var b = Task.Run(async () => { await start.Task; configuration.Change("5"); }, Token);
            var c = Task.Run(async () => { await start.Task; cancellation.Cancel(); work.ReleaseAll(); }, Token);
            start.SetResult();
            await Wait(Task.WhenAll(a, b, c));
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
            Assert.Equal(int.Parse(configuration.Root[ConfigurationFixture.Key]!, System.Globalization.CultureInfo.InvariantCulture), scheduler.Limit);
            Assert.Equal(0, scheduler.OccupiedCount);
            configuration.Change("invalid");
            int retained = scheduler.Limit;
            configuration.Change("invalid");
            Assert.Equal(retained, scheduler.Limit);
            configuration.Change("3");
            var probe = new Work(4);
            Task<IReadOnlyList<OperationOutcome<int>>> recovered = scheduler.ScheduleAsync(probe.Operations, Token);
            for (int index = 0; index < 3; index++) { _ = await probe.Started(); }
            Assert.Equal(3, scheduler.OccupiedCount);
            probe.ReleaseAll();
            await Wait(recovered);
            Assert.Equal(0, scheduler.OccupiedCount);
        }
    }
}
