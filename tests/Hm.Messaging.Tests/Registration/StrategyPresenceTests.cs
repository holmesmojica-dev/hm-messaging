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
