using Hm.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class DynamicConfigurationTests
{
    [Theory]
    [InlineData("10", "20", 20, ConfigurationChangeStatus.Accepted)]
    [InlineData("10", "0", 1, ConfigurationChangeStatus.Normalized)]
    [InlineData("20", "50", 32, ConfigurationChangeStatus.Normalized)]
    [InlineData("10", "33", 32, ConfigurationChangeStatus.Normalized)]
    [InlineData("40", "50", 32, ConfigurationChangeStatus.Normalized)]
    [InlineData("0", "1", 1, ConfigurationChangeStatus.Accepted)]
    [InlineData("10", "-5", 10, ConfigurationChangeStatus.Rejected)]
    [InlineData("10", "text", 10, ConfigurationChangeStatus.Rejected)]
    [InlineData("10", "", 10, ConfigurationChangeStatus.Rejected)]
    [InlineData("10", " ", 10, ConfigurationChangeStatus.Rejected)]
    [InlineData("10", "2147483648", 10, ConfigurationChangeStatus.Rejected)]
    [InlineData("10", null, 10, ConfigurationChangeStatus.Rejected)]
    public void RawChangesProduceCorrectSnapshotsAndEffectiveLimits(string initial, string? requested, int effective, ConfigurationChangeStatus status)
    {
        using var config = new ConfigurationFixture(initial);
        var reports = new List<ConfigurationChangeResult>();
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(reports.Add);
        using (container)
        {
            reports.Clear();
            int previous = scheduler.Limit;

            config.Change(requested);

            ConfigurationChangeResult report = Assert.Single(reports);
            Assert.Equal(ConfigurationFixture.Key, report.OptionPath);
            Assert.Equal(previous.ToString(System.Globalization.CultureInfo.InvariantCulture), report.PreviousValue);
            Assert.Equal(requested, report.RequestedValue);
            Assert.Equal(status, report.Status);
            Assert.Equal(effective.ToString(System.Globalization.CultureInfo.InvariantCulture), report.EffectiveValue);
            Assert.Equal(effective, scheduler.Limit);
            if (status != ConfigurationChangeStatus.Accepted) { Assert.False(string.IsNullOrWhiteSpace(report.Reason)); }
            Assert.Equal(requested, config.Root[ConfigurationFixture.Key]);
        }
    }

    [Fact]
    public void InvalidAndMissingValuesRetainTheLastLimitAndRecoverWithoutRepeatedNotices()
    {
        using var config = new ConfigurationFixture();
        var reports = new List<ConfigurationChangeResult>();
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve(reports.Add);
        using (container)
        {
            config.Change("-5");
            config.Change("-5");
            config.Change("unrelated", "Other:Value");
            config.Change("-2");
            config.Change(null);
            config.Change("other", "Other:Value");
            Assert.Equal(10, scheduler.Limit);
            config.Change("20");
            config.Change("7");

            Assert.Equal(["-5", "-2", null, "20", "7"], reports.Select(report => report.RequestedValue));
            Assert.Equal(["10", "10", "10", "20", "7"], reports.Select(report => report.EffectiveValue));
            Assert.Equal(7, scheduler.Limit);
        }
    }

    [Fact]
    public void OnlyTheChosenNestedSectionIsObservedAndItsFullPathIsReported()
    {
        using var config = new ConfigurationFixture("10", "App:Messaging:MaxConcurrentSends");
        var reports = new List<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(config.Root.GetSection("App:Messaging"), reports.AddRange).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();

        config.Change("20", "Other:MaxConcurrentSends");
        Assert.Empty(reports);
        config.Change(null, "App:Messaging:MaxConcurrentSends");
        config.Change("7", "App:Messaging:MaxConcurrentSends");

        Assert.Equal([ConfigurationChangeStatus.Rejected, ConfigurationChangeStatus.Accepted], reports.Select(report => report.Status));
        Assert.All(reports, report => Assert.Equal("App:Messaging:MaxConcurrentSends", report.OptionPath));
        Assert.Equal(7, container.GetRequiredService<SendScheduler>().Limit);
    }

    [Theory]
    [InlineData("20", 20)]
    [InlineData("0", 1)]
    [InlineData("50", 32)]
    [InlineData("10", 10)]
    public void ResolutionInitializesFromTheLatestValueWithoutReplayingChanges(string current, int expectedLimit)
    {
        using var config = new ConfigurationFixture();
        var reports = new List<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(config.Root, reports.AddRange).AddMessagingExample();
        config.Change(current);
        using ServiceProvider container = services.BuildServiceProvider();

        IMessaging first = container.GetRequiredService<IMessaging>();
        Assert.Same(first, container.GetRequiredService<IMessaging>());
        Assert.Equal(expectedLimit, container.GetRequiredService<SendScheduler>().Limit);
        Assert.Empty(reports);
        config.Change("7");
        ConfigurationChangeResult report = Assert.Single(reports);
        Assert.Equal(expectedLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), report.PreviousValue);
        Assert.Equal(7.ToString(System.Globalization.CultureInfo.InvariantCulture), report.EffectiveValue);
    }

    [Fact]
    public void MonitoringWorksWithoutCallbackButRequiresActualReloadNotifications()
    {
        using var config = new ConfigurationFixture();
        (ServiceProvider container, SendScheduler scheduler) = config.Resolve();
        using (container)
        {
            config.Root[ConfigurationFixture.Key] = "20";
            Assert.Equal(10, scheduler.Limit);
            config.Root.Reload();
            Assert.Equal(20, scheduler.Limit);
            config.Change("invalid");
            Assert.Equal(20, scheduler.Limit);
            config.Change("7");
            Assert.Equal(7, scheduler.Limit);
        }
    }

    [Fact]
    public void FixedConfigurationDoesNotFollowCapturedConfigurationReloads()
    {
        using var config = new ConfigurationFixture();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(options => options.MaxConcurrentSends = int.Parse(config.Root[ConfigurationFixture.Key]!, System.Globalization.CultureInfo.InvariantCulture)).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();

        config.Change("20");

        Assert.Equal(10, container.GetRequiredService<SendScheduler>().Limit);
        Assert.Null(container.GetService<MessagingConfigurationMonitor>());
    }
}
