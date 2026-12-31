using System.Collections.Concurrent;
using System.Text.Json;
using Hm.Messaging.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class StrategyPresenceTests
{
    private const string Section = "Application:Messaging";
    private const string StrategyKey = nameof(MessagingOptions.SchedulingStrategy);
    private const string LimitKey = nameof(MessagingOptions.MaxConcurrentSends);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ProvidersExposeNullAndMissingDifferentlyAndOnlyMissingUsesDefault(bool json, bool nested)
    {
        using ConfigurationRoot missing = Create(json, nested, new Dictionary<string, string?> { [LimitKey] = "10" });
        IConfiguration missingOptions = nested ? missing.GetSection(Section) : missing;
        Assert.Null(missingOptions[StrategyKey]);
        Assert.DoesNotContain(missingOptions.GetChildren(), child => child.Key == StrategyKey);
        var defaults = new ServiceCollection();
        _ = defaults.AddHmMessaging(missingOptions).AddMessagingExample();
        using ServiceProvider container = defaults.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        Assert.Equal(SchedulingStrategy.RoundRobin, container.GetRequiredService<SendScheduler>().Strategy);

        using ConfigurationRoot explicitNull = Create(json, nested, new Dictionary<string, string?> { [LimitKey] = "50", [StrategyKey] = null });
        IConfiguration nullOptions = nested ? explicitNull.GetSection(Section) : explicitNull;
        Assert.Null(nullOptions[StrategyKey]);
        Assert.Contains(nullOptions.GetChildren(), child => child.Key == StrategyKey);
        var invalid = new ServiceCollection();
        int callbacks = 0;
        OptionsValidationException failure = Assert.Throws<OptionsValidationException>(() => invalid.AddHmMessaging(nullOptions, _ => callbacks++));
        Assert.Contains(nested ? $"{Section}:{StrategyKey}" : StrategyKey, failure.Message, StringComparison.Ordinal);
        Assert.Empty(invalid);
        Assert.Equal(0, callbacks);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitNullAtSingletonInitializationFailsCleansUpAndCanRecover(bool json, bool nested)
    {
        using ConfigurationRoot root = Create(json, nested, new Dictionary<string, string?> { [LimitKey] = "10", [StrategyKey] = "Sequential" });
        IConfiguration options = nested ? root.GetSection(Section) : root;
        var tracked = new TrackingConfiguration(options);
        var services = new ServiceCollection();
        int callbacks = 0;
        _ = services.AddHmMessaging(tracked, _ => callbacks++).AddMessagingExample();
        options[StrategyKey] = null;
        using ServiceProvider container = services.BuildServiceProvider();

        _ = Assert.Throws<OptionsValidationException>(container.GetRequiredService<IMessaging>);
        Assert.Equal(0, tracked.ActiveSubscriptions);
        options[StrategyKey] = "Sequential";
        _ = container.GetRequiredService<IMessaging>();
        Assert.Equal(SchedulingStrategy.Sequential, container.GetRequiredService<SendScheduler>().Strategy);
        Assert.Equal(1, tracked.ActiveSubscriptions);
        Assert.Equal(0, callbacks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VisibleNullKeyIsRejectedRegardlessOfItsCasing(bool json)
    {
        using ConfigurationRoot root = Create(json, false, new Dictionary<string, string?> { [LimitKey] = "10", ["schedulingstrategy"] = null });
        var services = new ServiceCollection();
        _ = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(root));
        Assert.Empty(services);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActualRuntimeRemovalRetainsLastStrategyAndLimitUntilValidValuesReturn(bool nested)
    {
        string limitPath = nested ? $"{Section}:{LimitKey}" : LimitKey;
        string strategyPath = nested ? $"{Section}:{StrategyKey}" : StrategyKey;
        using var fixture = new ConfigurationFixture("10", limitPath);
        fixture.Change("Sequential", strategyPath);
        IConfiguration options = nested ? fixture.Root.GetSection(Section) : fixture.Root;
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(options, batches.Add).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();

        fixture.Remove(strategyPath);
        Assert.DoesNotContain(options.GetChildren(), child => child.Key == StrategyKey);
        ConfigurationChangeResult removedStrategy = Assert.Single(Assert.Single(batches));
        Assert.Equal(ConfigurationChangeStatus.Rejected, removedStrategy.Status);
        Assert.Null(removedStrategy.RequestedValue);
        Assert.Equal("Sequential", removedStrategy.EffectiveValue);
        fixture.Remove(limitPath);
        Assert.Empty(options.GetChildren());
        Assert.Equal(ConfigurationChangeStatus.Rejected, Assert.Single(batches[1]).Status);
        Assert.Equal(10, scheduler.Limit);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);

        fixture.Change("RoundRobin", strategyPath);
        Assert.Equal(SchedulingStrategy.RoundRobin, scheduler.Strategy);
        Assert.Equal(10, scheduler.Limit);
        Assert.Equal(ConfigurationChangeStatus.Accepted, Assert.Single(batches[2]).Status);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RuntimePresenceChangesNotifyOnceEvenWhenRawValueRemainsNull(bool nested, bool lowercaseKey)
    {
        string limitPath = nested ? $"{Section}:{LimitKey}" : LimitKey;
        string key = lowercaseKey ? "schedulingstrategy" : StrategyKey;
        string strategyPath = nested ? $"{Section}:{key}" : key;
        using var fixture = new ConfigurationFixture("10", limitPath);
        IConfiguration options = nested ? fixture.Root.GetSection(Section) : fixture.Root;
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(options, batches.Add).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        Assert.Empty(batches);

        fixture.Change(null, strategyPath);
        ConfigurationChangeResult introduced = Assert.Single(Assert.Single(batches));
        Assert.Equal(ConfigurationChangeStatus.Rejected, introduced.Status);
        fixture.Root.Reload();
        fixture.Change("unrelated", "Other:Value");
        _ = Assert.Single(batches);
        fixture.Remove(strategyPath);
        Assert.Equal(2, batches.Count);
        fixture.Root.Reload();
        Assert.Equal(2, batches.Count);
        fixture.Change(null, strategyPath);
        fixture.Change("Sequential", strategyPath);
        fixture.Remove(strategyPath);
        fixture.Root.Reload();
        fixture.Change(null, strategyPath);
        fixture.Change(null, strategyPath);

        Assert.Equal(6, batches.Count);
        ConfigurationChangeResult[] results = [.. batches.Select(batch => Assert.Single(batch))];
        Assert.Equal([ConfigurationChangeStatus.Rejected, ConfigurationChangeStatus.Rejected, ConfigurationChangeStatus.Rejected,
            ConfigurationChangeStatus.Accepted, ConfigurationChangeStatus.Rejected, ConfigurationChangeStatus.Rejected], results.Select(result => result.Status));
        Assert.Equal(["RoundRobin", "RoundRobin", "RoundRobin", "Sequential", "Sequential", "Sequential"], results.Select(result => result.EffectiveValue));
        Assert.All(results, result => Assert.Equal(nested ? $"{Section}:{StrategyKey}" : StrategyKey, result.OptionPath));
        Assert.Null(results[0].RequestedValue);
        Assert.Equal("RoundRobin", results[0].PreviousValue);
        Assert.Equal(10, scheduler.Limit);
        Assert.Equal(SchedulingStrategy.Sequential, scheduler.Strategy);
    }

    [Fact]
    public void IntroducedNullAndValidConcurrencyChangeAreReportedTogetherWithoutRejectingTheValidChange()
    {
        using var fixture = new ConfigurationFixture();
        var batches = new List<IReadOnlyList<ConfigurationChangeResult>>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(fixture.Root, batches.Add).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        fixture.Root[LimitKey] = "20";
        fixture.Root[StrategyKey] = null;
        fixture.Root.Reload();

        IReadOnlyList<ConfigurationChangeResult> batch = Assert.Single(batches);
        Assert.Equal([LimitKey, StrategyKey], batch.Select(result => result.OptionPath));
        Assert.Equal([ConfigurationChangeStatus.Accepted, ConfigurationChangeStatus.Rejected], batch.Select(result => result.Status));
        Assert.Equal(["20", "RoundRobin"], batch.Select(result => result.EffectiveValue));
        Assert.Equal(20, container.GetRequiredService<SendScheduler>().Limit);
        Assert.Equal(SchedulingStrategy.RoundRobin, container.GetRequiredService<SendScheduler>().Strategy);
        fixture.Root.Reload();
        _ = Assert.Single(batches);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PresenceObservationsRemainOrderedDuringBlockedCallbacksAndRecoverAfterFailures(bool fail)
    {
        using var fixture = new ConfigurationFixture();
        var batches = new ConcurrentQueue<IReadOnlyList<ConfigurationChangeResult>>();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var original = new InvalidOperationException("Consumer callback failed.");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(fixture.Root, results =>
        {
            batches.Enqueue(results);
            if (results[0].RequestedValue != "11") { return; }
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10), cancellation)) { throw new TimeoutException("Callback was not released."); }
            if (fail) { throw original; }
        }).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        var first = Task.Run(() => fixture.Change("11"), cancellation);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            fixture.Change(null, StrategyKey);
            fixture.Change(null, StrategyKey);
            fixture.Remove(StrategyKey);
            _ = Assert.Single(batches);
            Assert.Equal(11, container.GetRequiredService<SendScheduler>().Limit);
            Assert.Equal(SchedulingStrategy.RoundRobin, container.GetRequiredService<SendScheduler>().Strategy);
        }
        finally { release.Set(); }
        if (fail)
        {
            AggregateException error = await Assert.ThrowsAsync<AggregateException>(() => first);
            MessagingException wrapped = Assert.IsType<MessagingException>(Assert.Single(error.Flatten().InnerExceptions));
            Assert.Same(original, wrapped.InnerException);
            _ = Assert.Single(batches);
        }
        else
        {
            await first.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            Assert.Equal(3, batches.Count);
            Assert.Equal([LimitKey, StrategyKey, StrategyKey], batches.Select(batch => Assert.Single(batch).OptionPath));
        }
        fixture.Change(null, StrategyKey);
        Assert.Equal(fail ? 2 : 4, batches.Count);
        Assert.Equal(ConfigurationChangeStatus.Rejected, Assert.Single(batches.Last()).Status);
        fixture.Root.Reload();
        Assert.Equal(fail ? 2 : 4, batches.Count);
    }

    private static ConfigurationRoot Create(bool json, bool nested, IReadOnlyDictionary<string, string?> values)
    {
        if (!json)
        {
            return (ConfigurationRoot)new ConfigurationBuilder().AddInMemoryCollection(values.Select(pair =>
                new KeyValuePair<string, string?>(nested ? $"{Section}:{pair.Key}" : pair.Key, pair.Value))).Build();
        }
        object content = nested ? new { Application = new { Messaging = values } } : values;
        using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(content));
        return (ConfigurationRoot)new ConfigurationBuilder().AddJsonStream(stream).Build();
    }
}
