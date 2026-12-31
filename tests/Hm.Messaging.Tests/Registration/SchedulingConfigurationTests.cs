using Hm.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using Work = Hm.Messaging.Tests.Scheduling.SendSchedulerTests.Work;

namespace Hm.Messaging.Tests.Registration;

public sealed class SchedulingConfigurationTests
{
    private const string StrategyKey = nameof(MessagingOptions.SchedulingStrategy);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, SchedulingStrategy.RoundRobin)]
    [InlineData("RoundRobin", SchedulingStrategy.RoundRobin)]
    [InlineData("roundrobin", SchedulingStrategy.RoundRobin)]
    [InlineData("ROUNDROBIN", SchedulingStrategy.RoundRobin)]
    [InlineData("Sequential", SchedulingStrategy.Sequential)]
    [InlineData("sEqUeNtIaL", SchedulingStrategy.Sequential)]
    public void InitialStrategyAcceptsOnlyNamesAndDefaultsWhenMissing(string? requested, SchedulingStrategy expected)
    {
        using var config = new ConfigurationFixture();
        if (requested is not null) { config.Root[StrategyKey] = requested; }
        var notifications = new List<IReadOnlyList<ConfigurationChangeResult>>();
        using ServiceProvider container = Resolve(config, notifications.Add);
        Assert.Equal(expected, container.GetRequiredService<SendScheduler>().Strategy);
        Assert.Empty(notifications);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("-1")]
    [InlineData("Sequential ")]
    [InlineData("Unknown")]
    [InlineData("RoundRobin, Sequential")]
    public void InvalidInitialStrategyRejectsAllServicesBeforeAnyNormalizationCallback(string requested)
    {
        using var config = new ConfigurationFixture("50");
        config.Root[StrategyKey] = requested;
        var services = new ServiceCollection();
        int calls = 0;
        OptionsValidationException exception = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(config.Root, _ => calls++));
        Assert.Contains(StrategyKey, exception.Message, StringComparison.Ordinal);
        Assert.Empty(services);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void TypedOptionsRejectUndefinedStrategies(int value)
    {
        var services = new ServiceCollection();
        _ = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(options => options.SchedulingStrategy = (SchedulingStrategy)value));
        Assert.Empty(services);
    }

    [Fact]
    public void TypedOptionsCopyStrategyAndNormalizeConcurrencyWithoutMonitoring()
    {
        var services = new ServiceCollection();
        MessagingOptions? captured = null;
        _ = services.AddHmMessaging(options =>
        {
            options.MaxConcurrentSends = 0;
            options.SchedulingStrategy = SchedulingStrategy.Sequential;
            captured = options;
        }).AddMessagingExample();
        captured!.SchedulingStrategy = SchedulingStrategy.RoundRobin;
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        Assert.Equal(1, scheduler.Limit);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);
        Assert.Null(container.GetService<MessagingConfigurationMonitor>());
        Assert.Equal(SchedulingStrategy.RoundRobin, new MessagingOptions().SchedulingStrategy);
    }

    [Fact]
    public void RuntimeIntroductionRemovalAndSectionDisappearancePreserveLastValidValues()
    {
        using var config = new ConfigurationFixture("3");
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        using ServiceProvider container = Resolve(config, batches.Add);
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        config.Change("Sequential", StrategyKey);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);
        Assert.Equal("RoundRobin", Assert.Single(batches[0]).PreviousValue);
        config.Change(null, StrategyKey);
        Assert.Equal(ConfigurationChangeStatus.Rejected, Assert.Single(batches[1]).Status);
        Assert.Equal("Sequential", Assert.Single(batches[1]).EffectiveValue);
        config.Change(null);
        Assert.Equal(3, scheduler.Limit);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);
        config.Change("Sequential", StrategyKey);
        Assert.Equal(4, batches.Count);
        Assert.Equal(ConfigurationChangeStatus.Accepted, Assert.Single(batches[3]).Status);
    }

    [Theory]
    [InlineData("0", "sequential", 1, SchedulingStrategy.Sequential, ConfigurationChangeStatus.Normalized, ConfigurationChangeStatus.Accepted)]
    [InlineData("20", "0", 20, SchedulingStrategy.RoundRobin, ConfigurationChangeStatus.Accepted, ConfigurationChangeStatus.Rejected)]
    [InlineData("invalid", "Sequential", 10, SchedulingStrategy.Sequential, ConfigurationChangeStatus.Rejected, ConfigurationChangeStatus.Accepted)]
    [InlineData("-1", "invalid", 10, SchedulingStrategy.RoundRobin, ConfigurationChangeStatus.Rejected, ConfigurationChangeStatus.Rejected)]
    public void ChangedPropertiesValidateIndependentlyAndProduceOneImmutableBatch(string limit, string strategy, int expectedLimit,
        SchedulingStrategy expectedStrategy, ConfigurationChangeStatus limitStatus, ConfigurationChangeStatus strategyStatus)
    {
        using var config = new ConfigurationFixture();
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        using ServiceProvider container = Resolve(config, batches.Add);
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        config.Root[ConfigurationFixture.Key] = limit;
        config.Root[StrategyKey] = strategy;
        config.Root.Reload();

        IReadOnlyList<ConfigurationChangeResult> results = Assert.Single(batches);
        Assert.Equal(2, results.Count);
        Assert.Equal([ConfigurationFixture.Key, StrategyKey], results.Select(result => result.OptionPath));
        Assert.Equal([limitStatus, strategyStatus], results.Select(result => result.Status));
        Assert.Equal(["10", "RoundRobin"], results.Select(result => result.PreviousValue));
        Assert.Equal(expectedLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), results[0].EffectiveValue);
        Assert.Equal(expectedStrategy.ToString(), results[1].EffectiveValue);
        Assert.Equal(expectedLimit, scheduler.Limit);
        Assert.Equal(expectedStrategy, scheduler.Strategy);
        _ = Assert.Throws<NotSupportedException>(() => ((IList<ConfigurationChangeResult>)results).Clear());
        config.Root.Reload();
        _ = Assert.Single(batches);
    }

    [Fact]
    public void RawChangesNotifyEvenWhenEffectiveValuesStayTheSameAndUnchangedPropertiesAreExcluded()
    {
        using var config = new ConfigurationFixture("32");
        config.Root[StrategyKey] = "Sequential";
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        using ServiceProvider container = Resolve(config, batches.Add);
        config.Change("50");
        config.Change("sequential", StrategyKey);
        config.Root.Reload();
        Assert.Equal(2, batches.Count);
        Assert.Equal(ConfigurationChangeStatus.Normalized, Assert.Single(batches[0]).Status);
        Assert.Equal("32", Assert.Single(batches[0]).PreviousValue);
        Assert.Equal("32", Assert.Single(batches[0]).EffectiveValue);
        Assert.Equal(ConfigurationChangeStatus.Accepted, Assert.Single(batches[1]).Status);
        Assert.Equal("Sequential", Assert.Single(batches[1]).EffectiveValue);
    }

    [Fact]
    public async Task OneReloadAdoptsLimitAndStrategyAtomicallyAndNotifiesBeforeTransitionCompletion()
    {
        using var config = new ConfigurationFixture("1");
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        using ServiceProvider container = Resolve(config, batches.Add);
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        var a = new Work(4);
        var b = new Work(1);
        Task<IReadOnlyList<OperationOutcome<int>>> ta = scheduler.ScheduleAsync(a.Operations, Token);
        _ = await a.Started();
        Task<IReadOnlyList<OperationOutcome<int>>> tb = scheduler.ScheduleAsync(b.Operations, Token);
        config.Root[ConfigurationFixture.Key] = "3";
        config.Root[StrategyKey] = "Sequential";
        config.Root.Reload();
        Assert.Equal(1, scheduler.OccupiedCount); // An intermediate limit-only update would admit more work.
        Assert.Equal(3, scheduler.Limit);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);
        Assert.Equal("Sequential", Assert.Single(batches)[1].EffectiveValue);
        Assert.False(ta.IsCompleted);
        Assert.False(a.Starts.Reader.TryRead(out _));
        Assert.False(b.Starts.Reader.TryRead(out _));
        config.Change("RoundRobin", StrategyKey);
        Assert.Equal(1, await a.Started());
        _ = await b.Started();
        a.ReleaseAll(); b.ReleaseAll();
        _ = await Task.WhenAll(ta, tb).WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Fact]
    public void GroupedCallbacksRemainSerializedDuringReentrantChanges()
    {
        using var config = new ConfigurationFixture();
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        int active = 0;
        using ServiceProvider container = Resolve(config, results =>
        {
            Assert.Equal(1, ++active);
            batches.Add(results);
            if (batches.Count == 1)
            {
                config.Root[ConfigurationFixture.Key] = "7";
                config.Root[StrategyKey] = "RoundRobin";
                config.Root.Reload();
            }
            active--;
        });
        config.Root[ConfigurationFixture.Key] = "20";
        config.Root[StrategyKey] = "Sequential";
        config.Root.Reload();
        Assert.Equal(2, batches.Count);
        Assert.All(batches, batch => Assert.Equal(2, batch.Count));
        Assert.Equal(["20", "Sequential"], batches[0].Select(result => result.EffectiveValue));
        Assert.Equal(["7", "RoundRobin"], batches[1].Select(result => result.EffectiveValue));
    }

    [Theory]
    [InlineData("Sequential", SchedulingStrategy.Sequential)]
    [InlineData(null, SchedulingStrategy.RoundRobin)]
    public void StrategyBaselineIsRevalidatedSilentlyAndFailedInitializationCanRecover(string? corrected, SchedulingStrategy expected)
    {
        using var config = new ConfigurationFixture();
        var tracked = new TrackingConfiguration(config.Root);
        var services = new ServiceCollection();
        int notifications = 0;
        _ = services.AddHmMessaging(tracked, _ => notifications++).AddMessagingExample();
        config.Root[StrategyKey] = "1";
        using ServiceProvider container = services.BuildServiceProvider();
        _ = Assert.Throws<OptionsValidationException>(container.GetRequiredService<IMessaging>);
        Assert.Equal(0, tracked.ActiveSubscriptions);
        if (corrected is null) { config.Remove(StrategyKey); }
        else { config.Root[StrategyKey] = corrected; }
        _ = container.GetRequiredService<IMessaging>();
        Assert.Equal(expected, container.GetRequiredService<SendScheduler>().Strategy);
        Assert.Equal(1, tracked.ActiveSubscriptions);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public void ReloadBetweenBaselinePropertyReadsForcesAFreshSilentBaseline()
    {
        using var config = new ConfigurationFixture();
        var tracked = new TrackingConfiguration(config.Root);
        var services = new ServiceCollection();
        int notifications = 0;
        _ = services.AddHmMessaging(tracked, _ => notifications++).AddMessagingExample();
        int reads = 0;
        tracked.BeforeRead = () =>
        {
            if (++reads != 2) { return; }
            config.Root[ConfigurationFixture.Key] = "20";
            config.Root[StrategyKey] = "Sequential";
            config.Root.Reload();
        };
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        Assert.Equal(20, scheduler.Limit);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public async Task ConsumerConfigurationGetterDoesNotHoldCoreStateLockDuringDisposal()
    {
        using var config = new ConfigurationFixture();
        var tracked = new TrackingConfiguration(config.Root);
        var services = new ServiceCollection();
        int notifications = 0;
        _ = services.AddHmMessaging(tracked, _ => notifications++).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        MessagingConfigurationMonitor monitor = container.GetRequiredService<MessagingConfigurationMonitor>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        tracked.BeforeRead = () =>
        {
            _ = entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10), Token)) { throw new TimeoutException("Configuration getter was not released."); }
        };
        var reload = Task.Run(() => config.Change("20"), Token);
        Task[] disposals = [];
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
            disposals = [Task.Run(monitor.Dispose, Token), Task.Run(monitor.Dispose, Token)];
            // Native unsubscription may wait for the source getter. Another idempotent disposal must
            // still acquire Core's state lock and return while that source callback is blocked.
            _ = await Task.WhenAny(disposals).WaitAsync(TimeSpan.FromSeconds(10), Token);
            Assert.Equal(10, scheduler.Limit);
        }
        finally { release.Set(); }
        await Task.WhenAll(disposals.Append(reload)).WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal(10, scheduler.Limit);
        Assert.Equal(0, notifications);
        Assert.Equal(0, tracked.ActiveSubscriptions);
    }

    private static ServiceProvider Resolve(ConfigurationFixture config, Action<IReadOnlyList<ConfigurationChangeResult>> callback)
    {
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(config.Root, callback).AddMessagingExample();
        ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        return container;
    }
}
