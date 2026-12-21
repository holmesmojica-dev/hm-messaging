namespace Hm.Messaging.Internal;

internal sealed class Messaging : IMessaging
{
    private readonly IReadOnlyList<ProviderInfo> providers;

    internal Messaging(IEnumerable<IMessagingProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        var identities = new HashSet<ProviderId>();
        var metadata = new List<ProviderInfo>();
        foreach (IMessagingProvider provider in providers)
        {
            if (provider is null || provider.ProviderId is null || provider.ProviderId.Value == Guid.Empty ||
                provider.ChannelId is null || provider.TransportId is null)
            {
                throw new InvalidOperationException("Every provider must supply non-null, valid instance, channel, and transport identifiers.");
            }
            if (!identities.Add(provider.ProviderId))
            {
                throw new InvalidOperationException("Provider identifiers must be unique by value across all configured instances.");
            }
            metadata.Add(new ProviderInfo(provider.ProviderId, provider.ChannelId, provider.TransportId));
        }

        this.providers = metadata.Count == 0
            ? throw new InvalidOperationException("At least one messaging provider must be registered.")
            : Array.AsReadOnly(metadata.ToArray());
    }

    public IReadOnlyList<ProviderInfo> GetProviders()
    {
        return providers;
    }

    public Task<MessagingResult> SendAsync(MessageRequest request, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Sending is not implemented in this milestone; only registration, discovery, and configuration are available.");
    }

    public Task<MessagingResult> SendAsync(IEnumerable<MessageRequest> requests, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Sending is not implemented in this milestone; only registration, discovery, and configuration are available.");
    }
}
