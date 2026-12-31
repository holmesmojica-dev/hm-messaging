using System.Collections.Concurrent;
using Hm.Messaging.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hm.Messaging.Tests.Registration;

internal sealed class TestProvider : IMessagingProvider, IDisposable
{
    internal int Calls { get; private set; }
    internal bool Disposed { get; private set; }
    public ProviderId ProviderId { get; init; } = ProviderId.Create();
    public ChannelId ChannelId { get; init; } = ChannelId.Create("dev.example.channel");
    public TransportId TransportId { get; init; } = TransportId.Create("primary");

    public ValidationResult ValidatePayload(IMessagePayload payload)
    {
        Calls++;
        return ValidationResult.Success();
    }

    public Task<ProviderSendResult> SendAsync(IMessagePayload payload, CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(ProviderSendResult.Accepted());
    }

    public void Dispose()
    {
        Disposed = true;
    }
}

internal static class TestProviderExtensions
{
    internal static IMessagingBuilder AddMessagingExample(this IMessagingBuilder builder, ProviderId? id = null)
    {
        _ = builder.Services.AddSingleton<IMessagingProvider>(_ => new TestProvider { ProviderId = id ?? ProviderId.Create() });
        return builder;
    }
}

internal sealed class ConfigurationFixture : IDisposable
{
    internal const string Key = nameof(MessagingOptions.MaxConcurrentSends);
    private readonly ConcurrentConfigurationProvider provider;
    internal IConfigurationRoot Root { get; }

    internal ConfigurationFixture(string? initial = "10", string key = Key)
    {
        provider = new ConcurrentConfigurationProvider();
        provider.Set(key, initial);
        Root = new ConfigurationRoot([provider]);
    }

    internal void Change(string? value, string key = Key)
    {
        Root[key] = value;
        Root.Reload();
    }

    internal void Remove(string key)
    {
        provider.Remove(key);
        Root.Reload();
    }

    internal (ServiceProvider Services, SendScheduler Scheduler) Resolve(Action<ConfigurationChangeResult>? callback = null)
    {
        var services = new ServiceCollection();
        _ = services.AddHmMessaging(Root, callback is null ? null : results => callback(results.Single())).AddMessagingExample();
        ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        return (container, container.GetRequiredService<SendScheduler>());
    }

    public void Dispose()
    {
        ((IDisposable)Root).Dispose();
    }

    private sealed class ConcurrentConfigurationProvider : ConfigurationProvider
    {
        internal void Remove(string key) { _ = Data.Remove(key); }

        internal ConcurrentConfigurationProvider()
        {
            Data = new ConcurrentDictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
