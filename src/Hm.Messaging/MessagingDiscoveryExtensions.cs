namespace Hm.Messaging;

/// <summary>Queries immutable provider metadata through <see cref="IMessaging.GetProviders" />.</summary>
/// <remarks>Queries are synchronous and preserve discovery order without caches, indexes, or provider instances.</remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// namespace DiscoveryExamples;
/// public static class Queries
/// {
///     public static ProviderInfo? Find(IMessaging messaging, ProviderId retainedId)
///         => messaging.GetProvider(retainedId);
/// }
/// </code>
/// </example>
public static class MessagingDiscoveryExtensions
{
    /// <summary>Finds the configured provider with the supplied instance identity.</summary>
    /// <param name="messaging">The messaging service supplying metadata.</param>
    /// <param name="providerId">The required provider instance identity.</param>
    /// <returns>The matching immutable descriptor, or null when no provider has that identity.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="messaging" /> or <paramref name="providerId" /> is null.</exception>
    public static ProviderInfo? GetProvider(this IMessaging messaging, ProviderId providerId)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        ArgumentNullException.ThrowIfNull(providerId);
        return messaging.GetProviders().FirstOrDefault(provider => provider.ProviderId == providerId);
    }

    /// <summary>Finds every provider with the supplied channel identity.</summary>
    /// <param name="messaging">The messaging service supplying metadata.</param>
    /// <param name="channelId">The required channel identity, compared by exact value.</param>
    /// <returns>An immutable snapshot in discovery order; empty when no providers match.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="messaging" /> or <paramref name="channelId" /> is null.</exception>
    public static IReadOnlyList<ProviderInfo> GetProviders(this IMessaging messaging, ChannelId channelId)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        ArgumentNullException.ThrowIfNull(channelId);
        return Array.AsReadOnly(messaging.GetProviders().Where(provider => provider.ChannelId == channelId).ToArray());
    }

    /// <summary>Finds every provider with the supplied transport value across all channels.</summary>
    /// <param name="messaging">The messaging service supplying metadata.</param>
    /// <param name="transportId">The required transport value, compared by exact value.</param>
    /// <returns>An immutable snapshot in discovery order; empty when no providers match.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="messaging" /> or <paramref name="transportId" /> is null.</exception>
    /// <remarks>A transport value is not globally unique. Results may include different channels; compare
    /// each descriptor's channel as well when identifying a logical transport.</remarks>
    public static IReadOnlyList<ProviderInfo> GetProviders(this IMessaging messaging, TransportId transportId)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        ArgumentNullException.ThrowIfNull(transportId);
        return Array.AsReadOnly(messaging.GetProviders().Where(provider => provider.TransportId == transportId).ToArray());
    }
}
