using Hm.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class ConfigurationConcurrencyTests
{
    [Fact]
    public void CallbackCanReadStateAndTriggerAnotherReloadWithoutDeadlockOrOverlap()
    {
        using var config = new ConfigurationFixture();
        var reports = new List<int>();
        SendScheduler? scheduler = null;
        int active = 0;
        (ServiceProvider container, SendScheduler state) = config.Resolve(result =>
        {
            Assert.Equal(1, ++active);
            Assert.Equal(result.EffectiveValue, scheduler!.Limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            reports.Add(int.Parse(result.EffectiveValue, System.Globalization.CultureInfo.InvariantCulture));
            if (result.EffectiveValue == "20") { config.Change("7"); }
            active--;
        });
        scheduler = state;
        using (container)
        {
            config.Change("20");
            Assert.Equal([20, 7], reports);
            Assert.Equal(7, scheduler.Limit);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SlowCallbacksPreserveFifoWhileLimitsAdvanceAndFailuresDiscardOnlyPendingNotices(bool fail)
    {
        using var config = new ConfigurationFixture();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reports = new List<int>();
        var original = new InvalidOperationException("Consumer callback failed.");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(result =>
        {
            reports.Add(int.Parse(result.EffectiveValue, System.Globalization.CultureInfo.InvariantCulture));
            if (result.EffectiveValue != "11") { return; }
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10), cancellation)) { throw new TimeoutException("Test did not release callback."); }
            if (fail) { throw original; }
        });
        using (container)
        {
            var first = Task.Run(() => config.Change("11"), cancellation);
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
                config.Change("12");
                config.Change("13");
                Assert.Equal(13, scheduler.Limit);
                Assert.Equal([11], reports);
            }
            finally { release.Set(); }

            if (fail)
            {
                AggregateException failure = await Assert.ThrowsAsync<AggregateException>(() => first);
                MessagingException wrapped = Assert.IsType<MessagingException>(Assert.Single(failure.Flatten().InnerExceptions));
                Assert.Same(original, wrapped.InnerException);
                Assert.Same(CoreErrorCodeCatalog.UnexpectedFailure, wrapped.Code);
                Assert.Contains("onConfigurationChangeResult", wrapped.Message, StringComparison.Ordinal);
                Assert.Equal([11], reports);
            }
            else
            {
                await first.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
                Assert.Equal([11, 12, 13], reports);
            }

            Assert.Equal(13, scheduler.Limit);
            config.Change("14");
            Assert.Equal(14, reports[^1]);
            Assert.Equal(14, scheduler.Limit);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposalDoesNotWaitForClaimedCallbackAndDiscardsPendingCallbacksAndFutureUpdates(bool fail)
    {
        using var config = new ConfigurationFixture();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reports = new List<int>();
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(result =>
        {
            reports.Add(int.Parse(result.EffectiveValue, System.Globalization.CultureInfo.InvariantCulture));
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10), cancellation)) { throw new TimeoutException("Test did not release callback."); }
            if (fail) { throw new InvalidOperationException("Callback failed after disposal."); }
        });
        var first = Task.Run(() => config.Change("11"), cancellation);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            config.Change("12");
            await Task.Run(container.Dispose, cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            config.Change("13");
            Assert.Equal(12, scheduler.Limit);
            Assert.Equal([11], reports);
        }
        finally { release.Set(); container.Dispose(); }
        if (fail) { _ = await Assert.ThrowsAsync<AggregateException>(() => first); }
        else { await first.WaitAsync(TimeSpan.FromSeconds(10), cancellation); }
        Assert.Equal([11], reports);
    }

    [Fact]
    public void RepeatedMonitorDisposalWithoutActiveCallbackStopsUpdatesAndNotifications()
    {
        using var config = new ConfigurationFixture();
        int callbacks = 0;
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(_ => callbacks++);
        using (container)
        {
            MessagingConfigurationMonitor monitor = container.GetRequiredService<MessagingConfigurationMonitor>();
            monitor.Dispose();
            monitor.Dispose();
            config.Change("20");

            Assert.Equal(10, scheduler.Limit);
            Assert.Equal(0, callbacks);
        }
    }

    [Fact]
    public async Task ConcurrentDisposalAndReloadLeaveNoCallbacksOrUpdatesAfterDisposal()
    {
        using var config = new ConfigurationFixture();
        using var start = new ManualResetEventSlim();
        int callbacks = 0;
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(_ => Interlocked.Increment(ref callbacks));
        var reload = Task.Run(() => { start.Wait(cancellation); config.Change("11"); }, cancellation);
        var dispose = Task.Run(() => { start.Wait(cancellation); container.Dispose(); }, cancellation);
        start.Set();
        await Task.WhenAll(reload, dispose).WaitAsync(TimeSpan.FromSeconds(10), cancellation);
        int count = Volatile.Read(ref callbacks);
        int limit = scheduler.Limit;

        config.Change("12");
        container.Dispose();

        Assert.Equal(count, Volatile.Read(ref callbacks));
        Assert.Equal(limit, scheduler.Limit);
    }

    [Fact]
    public void CallbackMayDisposeItsOwnContainerWithoutDeadlockOrFurtherNotifications()
    {
        using var config = new ConfigurationFixture();
        ServiceProvider? owned = null;
        int count = 0;
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(_ => { count++; owned!.Dispose(); });
        owned = container;

        config.Change("11");
        config.Change("12");

        Assert.Equal(1, count);
        Assert.Equal(11, scheduler.Limit);
        container.Dispose();
    }
}
