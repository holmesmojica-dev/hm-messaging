using Hm.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class ConfigurationInitializationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("invalid")]
    [InlineData("-1")]
    [InlineData("2147483648")]
    public void InvalidResolutionBaselineFailsFastCleansUpAndCanBeRetried(string? invalid)
    {
        using var fixture = new ConfigurationFixture();
        var tracked = new TrackingConfiguration(fixture.Root);
        var reports = new List<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(tracked, reports.AddRange).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        fixture.Change(invalid);

        OptionsValidationException failure = Assert.Throws<OptionsValidationException>(container.GetRequiredService<IMessaging>);

        Assert.Contains(ConfigurationFixture.Key, failure.Message, StringComparison.Ordinal);
        Assert.Empty(reports);
        Assert.Equal(1, tracked.Registrations);
        Assert.Equal(0, tracked.ActiveSubscriptions);
        // No partially initialized scheduler is cached either: resolving it retries validation.
        _ = Assert.Throws<OptionsValidationException>(container.GetRequiredService<SendScheduler>);
        Assert.Equal(2, tracked.Registrations);
        Assert.Equal(0, tracked.ActiveSubscriptions);

        fixture.Change("20");
        IMessaging messaging = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        Assert.Same(messaging, container.GetRequiredService<IMessaging>());
        Assert.Same(scheduler, container.GetRequiredService<MessagingConfigurationMonitor>().Scheduler);
        Assert.Equal(20, scheduler.Limit);
        Assert.Equal(3, tracked.Registrations);
        Assert.Equal(1, tracked.ActiveSubscriptions);
        Assert.Empty(reports);

        fixture.Change("20");
        fixture.Change("7");
        ConfigurationChangeResult report = Assert.Single(reports);
        Assert.Equal(20.ToString(System.Globalization.CultureInfo.InvariantCulture), report.PreviousValue);
        Assert.Equal(7, scheduler.Limit);
        Assert.Equal(1, tracked.ActiveSubscriptions);
        container.Dispose();
        Assert.Equal(0, tracked.ActiveSubscriptions);
    }

    [Fact]
    public void SubscriptionPrecedesTheBaselineReadAndRacingPreinitializationChangesRemainSilent()
    {
        using var fixture = new ConfigurationFixture();
        var tracked = new TrackingConfiguration(fixture.Root);
        var reports = new List<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(tracked, reports.AddRange).AddMessagingExample();
        tracked.OnSubscribe = () => fixture.Change("50");
        tracked.BeforeRead = () => Assert.Equal(1, tracked.ActiveSubscriptions);
        using ServiceProvider container = services.BuildServiceProvider();

        _ = container.GetRequiredService<IMessaging>();

        Assert.Equal(32, container.GetRequiredService<SendScheduler>().Limit);
        Assert.Empty(reports);
        Assert.Equal(1, tracked.ActiveSubscriptions);
        tracked.BeforeRead = null;
        fixture.Change("7");
        Assert.Equal("32", Assert.Single(reports).PreviousValue);
    }

    [Fact]
    public void RegistrationNormalizationNotificationIsPreservedButInitializationDoesNotNotifyAgain()
    {
        using var fixture = new ConfigurationFixture("50");
        var reports = new List<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(fixture.Root, reports.AddRange).AddMessagingExample();
        Assert.Null(Assert.Single(reports).PreviousValue);
        fixture.Change("0");
        using ServiceProvider container = services.BuildServiceProvider();

        _ = container.GetRequiredService<IMessaging>();

        _ = Assert.Single(reports);
        Assert.Equal(1, container.GetRequiredService<SendScheduler>().Limit);
        fixture.Change("10");
        Assert.Equal("1", reports[1].PreviousValue);
        Assert.Equal(2, reports.Count);
    }
}
