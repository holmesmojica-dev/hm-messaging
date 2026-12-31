using Hm.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class InitialConfigurationTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(10, 10)]
    [InlineData(16, 16)]
    [InlineData(32, 32)]
    [InlineData(33, 32)]
    [InlineData(50, 32)]
    [InlineData(int.MaxValue, 32)]
    public void FixedAndDynamicRegistrationShareNormalization(int requested, int expected)
    {
        using var config = new ConfigurationFixture(requested.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var fixedServices = new ServiceCollection();
        MessagingOptions? captured = null;
        _ = fixedServices.AddHmMessaging(options => { options.MaxConcurrentSends = requested; captured = options; }).AddMessagingExample();
        captured!.MaxConcurrentSends = 7;
        using ServiceProvider fixedContainer = fixedServices.BuildServiceProvider();
        _ = fixedContainer.GetRequiredService<IMessaging>();
        (ServiceProvider dynamicContainer, SendScheduler dynamicScheduler) = config.Resolve();
        using (dynamicContainer)
        {
            Assert.Equal(expected, fixedContainer.GetRequiredService<SendScheduler>().Limit);
            Assert.Equal(expected, dynamicScheduler.Limit);
        }
        Assert.DoesNotContain(fixedServices, descriptor => descriptor.ServiceType == typeof(MessagingConfigurationMonitor));
    }

    [Fact]
    public void DefaultAndUnassignedActionAreFixedAtOne()
    {
        var defaults = new ServiceCollection();
        var action = new ServiceCollection();
        _ = defaults.AddHmMessaging().AddMessagingExample();
        _ = action.AddHmMessaging(_ => { }).AddMessagingExample();
        using ServiceProvider first = defaults.BuildServiceProvider();
        using ServiceProvider second = action.BuildServiceProvider();

        Assert.Equal(1, first.GetRequiredService<SendScheduler>().Limit);
        Assert.Equal(1, second.GetRequiredService<SendScheduler>().Limit);
        Assert.Null(first.GetService<MessagingConfigurationMonitor>());
        Assert.Null(second.GetService<MessagingConfigurationMonitor>());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void NegativeOptionsAreRejectedBeforeAnyCoreRegistration(int requested)
    {
        var services = new ServiceCollection();
        using var config = new ConfigurationFixture(requested.ToString(System.Globalization.CultureInfo.InvariantCulture));
        int notifications = 0;

        _ = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(options => options.MaxConcurrentSends = requested));
        _ = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(config.Root, _ => notifications++));

        Assert.Empty(services);
        Assert.Equal(0, notifications);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("text")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    [InlineData("-2147483649")]
    public void MissingAndUnconvertibleInitialValuesNeverFallBackToDefault(string? value)
    {
        using var config = new ConfigurationFixture(value);
        var services = new ServiceCollection();
        int notifications = 0;

        OptionsValidationException failure = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(config.Root, _ => notifications++));

        Assert.Contains(nameof(MessagingOptions.MaxConcurrentSends), failure.Message, StringComparison.Ordinal);
        Assert.Empty(services);
        Assert.Equal(0, notifications);
        _ = Assert.Throws<OptionsValidationException>(() => services.AddHmMessaging(config.Root.GetSection("Missing")));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("10")]
    [InlineData("32")]
    public void InitiallyValidConfigurationDoesNotInvokeCallback(string value)
    {
        using var config = new ConfigurationFixture(value);
        int notifications = 0;
        (ServiceProvider container, _) = config.Resolve(_ => notifications++);
        using (container) { Assert.Equal(0, notifications); }
    }

    [Theory]
    [InlineData("0", 1)]
    [InlineData("40", 32)]
    public void InitialNormalizationNotifiesBeforeRegistrationWithCompleteImmutableSnapshot(string requested, int effective)
    {
        using var config = new ConfigurationFixture(requested, "Application:Messaging:MaxConcurrentSends");
        var services = new ServiceCollection();
        ConfigurationChangeResult? report = null;
        _ = services.AddHmMessaging(config.Root.GetSection("Application:Messaging"), result =>
        {
            Assert.Empty(services);
            report = Assert.Single(result);
        }).AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();

        Assert.NotNull(report);
        Assert.Equal("Application:Messaging:MaxConcurrentSends", report.OptionPath);
        Assert.Null(report.PreviousValue);
        Assert.Equal(requested, report.RequestedValue);
        Assert.Equal(effective.ToString(System.Globalization.CultureInfo.InvariantCulture), report.EffectiveValue);
        Assert.Equal(ConfigurationChangeStatus.Normalized, report.Status);
        Assert.False(string.IsNullOrWhiteSpace(report.Reason));
        Assert.All(typeof(ConfigurationChangeResult).GetProperties(), property => Assert.False(property.CanWrite));
        Assert.True(typeof(ConfigurationChangeResult).IsSealed);
        Assert.Equal("Hm.Messaging", typeof(ConfigurationChangeResult).Namespace);
        Assert.Equal(6, typeof(ConfigurationChangeResult).GetProperties().Length);
    }

    [Fact]
    public void ConsumerActionAndInitialCallbackFailuresLeaveNoPartialRegistration()
    {
        var original = new InvalidOperationException("Consumer failed.");
        var services = new ServiceCollection();
        using var config = new ConfigurationFixture("50");

        Assert.Same(original, Assert.Throws<InvalidOperationException>(() => services.AddHmMessaging(_ => throw original)));
        MessagingException failure = Assert.Throws<MessagingException>(() => services.AddHmMessaging(config.Root, _ => throw original));

        Assert.Same(original, failure.InnerException);
        Assert.Same(CoreErrorCodeCatalog.UnexpectedFailure, failure.Code);
        Assert.Contains("onConfigurationChangeResult", failure.Message, StringComparison.Ordinal);
        Assert.Empty(services);
    }
}
