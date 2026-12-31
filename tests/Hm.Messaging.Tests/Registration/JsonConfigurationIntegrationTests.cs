using System.Collections.Concurrent;
using Hm.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class JsonConfigurationIntegrationTests
{
    [Fact]
    public async Task RealJsonReloadsNormalizeRejectRemoveRestoreAndIgnoreUnrelatedChangesUntilDisposal()
    {
        using var fixture = new JsonConfigurationFixture();
        var reports = new ConcurrentQueue<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(fixture.Configuration, results => { foreach (ConfigurationChangeResult item in results) { reports.Enqueue(item); } }).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        CancellationToken cancellation = TestContext.Current.CancellationToken;

        (string? Value, bool Include, ConfigurationChangeStatus Status, int Effective)[] changes =
        [
            ("20", true, ConfigurationChangeStatus.Accepted, 20),
            ("50", true, ConfigurationChangeStatus.Normalized, 32),
            ("0", true, ConfigurationChangeStatus.Normalized, 1),
            ("-5", true, ConfigurationChangeStatus.Rejected, 1),
            ("", true, ConfigurationChangeStatus.Rejected, 1),
            ("2147483648", true, ConfigurationChangeStatus.Rejected, 1),
            ("invalid", true, ConfigurationChangeStatus.Rejected, 1),
            (null, false, ConfigurationChangeStatus.Rejected, 1),
            ("7", true, ConfigurationChangeStatus.Accepted, 7)
        ];
        int previous = 10;
        foreach ((string? value, bool include, ConfigurationChangeStatus status, int effective) in changes)
        {
            int before = reports.Count;
            string revision = fixture.Write(value, include);
            await fixture.WaitForReloadAsync(revision, cancellation);

            Assert.Equal(before + 1, reports.Count);
            ConfigurationChangeResult result = reports.Last();
            Assert.Equal(value, result.RequestedValue);
            Assert.Equal(previous.ToString(System.Globalization.CultureInfo.InvariantCulture), result.PreviousValue);
            Assert.Equal(effective.ToString(System.Globalization.CultureInfo.InvariantCulture), result.EffectiveValue);
            Assert.Equal(status, result.Status);
            Assert.Equal(effective, scheduler.Limit);
            Assert.Equal("Application:Messaging:MaxConcurrentSends", result.OptionPath);
            previous = effective;
        }

        int count = reports.Count;
        await fixture.WaitForReloadAsync(fixture.Write("7"), cancellation);
        Assert.Equal(count, reports.Count);
        container.Dispose();
        await fixture.WaitForReloadAsync(fixture.Write("20"), cancellation);
        Assert.Equal(count, reports.Count);
        Assert.Equal(7, scheduler.Limit);
    }

    [Theory]
    [InlineData("50", 32)]
    [InlineData("invalid", 7)]
    public async Task RealJsonChangesBeforeResolutionFormASilentBaselineAndInvalidInitializationCanRecover(string beforeResolution, int expected)
    {
        using var fixture = new JsonConfigurationFixture();
        var reports = new ConcurrentQueue<ConfigurationChangeResult>();
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(fixture.Configuration, results => { foreach (ConfigurationChangeResult item in results) { reports.Enqueue(item); } }).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        await fixture.WaitForReloadAsync(fixture.Write(beforeResolution), cancellation);
        if (beforeResolution == "invalid")
        {
            _ = Assert.Throws<OptionsValidationException>(container.GetRequiredService<IMessaging>);
            await fixture.WaitForReloadAsync(fixture.Write("7"), cancellation);
        }

        IMessaging messaging = container.GetRequiredService<IMessaging>();

        Assert.Same(messaging, container.GetRequiredService<IMessaging>());
        Assert.Equal(expected, container.GetRequiredService<SendScheduler>().Limit);
        Assert.Empty(reports);
        await fixture.WaitForReloadAsync(fixture.Write("20"), cancellation);
        ConfigurationChangeResult result = Assert.Single(reports);
        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), result.PreviousValue);
        Assert.Equal(20.ToString(System.Globalization.CultureInfo.InvariantCulture), result.EffectiveValue);
    }

    [Fact]
    public async Task BlockedConsumerDelaysTheNativeJsonProvidersNextReloadDespitePhysicalChangeNotification()
    {
        using var fixture = new JsonConfigurationFixture();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var physicalChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reports = new ConcurrentQueue<int>();
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(fixture.Configuration, results =>
        {
            ConfigurationChangeResult result = Assert.Single(results);
            reports.Enqueue(int.Parse(result.EffectiveValue, System.Globalization.CultureInfo.InvariantCulture));
            if (result.EffectiveValue != "11") { return; }
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(15), cancellation)) { throw new TimeoutException("Test callback was not released."); }
        }).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        SendScheduler scheduler = container.GetRequiredService<SendScheduler>();
        _ = fixture.Write("11");
        string nextRevision;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellation);
            // Microsoft's file provider has acquired its next token, but has not re-registered
            // its callback while Load/OnReload remains blocked by the consumer.
            using IDisposable observed = fixture.NextFileToken.RegisterChangeCallback(_ => physicalChanged.TrySetResult(), null);
            nextRevision = fixture.Write("12");
            await physicalChanged.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellation);

            Assert.Equal("11", fixture.Configuration[nameof(MessagingOptions.MaxConcurrentSends)]);
            Assert.Equal(11, scheduler.Limit);
            Assert.Equal([11], reports);
        }
        finally { release.Set(); }

        await fixture.WaitForReloadAsync(nextRevision, cancellation);
        Assert.Equal(12, scheduler.Limit);
        Assert.Equal([11, 12], reports);
    }
}
