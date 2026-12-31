using Hm.Messaging.Internal;
using Hm.Messaging.Tests.Registration;
using Xunit;
using Work = Hm.Messaging.Tests.Scheduling.SendSchedulerTests.Work;

namespace Hm.Messaging.Tests.Scheduling;

public sealed class SchedulerIsolationTests
{
    private static readonly AsyncLocal<string?> Ambient = new();
    [ThreadStatic] private static bool updateStack;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task PendingCallKeepsItsOwnContextAcrossAdmissionAndAwait(int admission)
    {
        using var configuration = new ConfigurationFixture("1");
        (Microsoft.Extensions.DependencyInjection.ServiceProvider? container, SendScheduler? scheduler) = configuration.Resolve();
        using (container)
        using (var cancellation = new CancellationTokenSource())
        {
            Ambient.Value = "first";
            var blocker = new Work(1);
            Task<IReadOnlyList<OperationOutcome<int>>> first = scheduler.ScheduleAsync(blocker.Operations, cancellation.Token);
            _ = await blocker.Started();
            Ambient.Value = "second";
            static async Task<string?> operation(CancellationToken ignoredToken)
            {
                string? before = Ambient.Value;
                Assert.False(updateStack);
                await Task.Yield();
                Assert.Equal(before, Ambient.Value);
                Ambient.Value = "modified only inside this operation";
                return before;
            }
            Task<IReadOnlyList<OperationOutcome<string?>>> second;
            if (admission == 3)
            {
                using (ExecutionContext.SuppressFlow()) { second = scheduler.ScheduleAsync([operation], Token); }
            }
            else { second = scheduler.ScheduleAsync([operation], Token); }
            Assert.Equal(1, scheduler.OccupiedCount);
            Ambient.Value = "unrelated admitting context";
            if (admission == 1)
            {
                updateStack = true;
                try { configuration.Change("2"); }
                finally { updateStack = false; }
            }
            else if (admission == 2)
            {
                // Cancel a waiting unrelated call; admission is triggered from cancellation.
                Task<IReadOnlyList<OperationOutcome<int>>> waiting = scheduler.ScheduleAsync([ignoredToken => Task.FromResult(0)], cancellation.Token);
                cancellation.Cancel();
                blocker.ReleaseAll();
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            }
            else { blocker.ReleaseAll(); }
            string? observed = Assert.Single(await second.WaitAsync(TimeSpan.FromSeconds(10), Token)).Result;
            Assert.Equal(admission == 3 ? null : "second", observed);
            Assert.Equal("unrelated admitting context", Ambient.Value);
            blocker.ReleaseAll();
            if (admission == 2) { _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first); }
            else { _ = await first.WaitAsync(TimeSpan.FromSeconds(10), Token); }
        }
    }

    [Fact]
    public async Task ParallelOperationsShareTheCapturedOriginButNotEachOthersMutations()
    {
        var scheduler = new SendScheduler(3);
        Ambient.Value = "origin";
        static async Task<string?> operation(CancellationToken ignoredToken)
        {
            string? original = Ambient.Value;
            Ambient.Value = Guid.NewGuid().ToString();
            await Task.Yield();
            return original;
        }
        IReadOnlyList<OperationOutcome<string?>> results = await scheduler.ScheduleAsync([operation, operation, operation], Token);
        Assert.All(results, result => Assert.Equal("origin", result.Result));
        Assert.Equal("origin", Ambient.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AllTaskExceptionsAndSynchronousFaultsArePreservedOnceAfterDraining(bool cancel)
    {
        var scheduler = new SendScheduler(3);
        using var cancellation = new CancellationTokenSource();
        var a = new InvalidOperationException("a");
        var b = new ArgumentException("b");
        var c = new NotSupportedException("c");
        var multiple = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        multiple.SetException([a, b]);
        var tail = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> group = scheduler.ScheduleAsync([
            ignoredToken => multiple.Task, ignoredToken => throw c, tail.Operations[0]], cancellation.Token);
        _ = await tail.Started();
        Assert.False(group.IsCompleted);
        if (cancel) { cancellation.Cancel(); }
        tail.ReleaseAll();
        if (cancel)
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => group);
            Assert.True(group.IsCanceled);
            Assert.Equal(0, scheduler.OccupiedCount);
            return;
        }
        IReadOnlyList<OperationOutcome<int>> outcomes = await group;
        Assert.Equal([a, b], outcomes[0].Exceptions);
        Assert.Same(c, Assert.Single(outcomes[1].Exceptions));
        Assert.Equal(0, outcomes[2].Result);
        Assert.Equal(0, scheduler.OccupiedCount);
    }

    [Fact]
    public async Task EmptyAndInvalidCollectionsFollowTheInternalContract()
    {
        var scheduler = new SendScheduler(1);
        Assert.Equal("operations", (await Assert.ThrowsAsync<ArgumentNullException>(() => scheduler.ScheduleAsync<int>(null!, Token))).ParamName);
        Assert.Equal("operations", (await Assert.ThrowsAsync<ArgumentException>(() => scheduler.ScheduleAsync<int>([null!], Token))).ParamName);
        Assert.Empty(await scheduler.ScheduleAsync<int>([], Token));
        Assert.Equal(0, scheduler.OccupiedCount);
    }
}
