namespace Hm.Messaging;

/// <summary>Describes a provider instance using only its immutable addressing identifiers.</summary>
/// <remarks>
/// This metadata exposes no provider object, implementation type, credentials, or configuration. It does
/// not register, discover, or resolve providers. The transport identity is relative to the channel; distinct
/// provider instances may share the same channel and transport pair. Consumers can filter metadata with LINQ.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// var info = new ProviderInfo(ProviderId.Create(),
///     ChannelId.Create("com.example.channels.alpha"), TransportId.Create("primary"));
/// string transportName = info.TransportId.Value; // "primary", within info.ChannelId
/// </code>
/// </example>
/// <seealso cref="IMessagingProvider" />
public sealed class ProviderInfo
{
    /// <summary>Creates an immutable metadata record retaining the three supplied identifiers.</summary>
    /// <param name="providerId">The non-null identity of the configured instance.</param>
    /// <param name="channelId">The non-null channel supported by that instance.</param>
    /// <param name="transportId">The non-null transport identity within that channel.</param>
    /// <exception cref="ArgumentNullException">Any supplied identifier is null; the parameter name identifies it.</exception>
    /// <remarks>Construction performs no registration or uniqueness check against other descriptors.</remarks>
    public ProviderInfo(ProviderId providerId, ChannelId channelId, TransportId transportId)
    {
        ArgumentNullException.ThrowIfNull(providerId);
        ArgumentNullException.ThrowIfNull(channelId);
        ArgumentNullException.ThrowIfNull(transportId);
        ProviderId = providerId;
        ChannelId = channelId;
        TransportId = transportId;
    }

    /// <summary>Gets the identity of the described provider instance.</summary>
    /// <value>The original, non-null instance identifier.</value>
    public ProviderId ProviderId { get; }

    /// <summary>Gets the provider's communication channel.</summary>
    /// <value>The original, non-null channel identifier.</value>
    public ChannelId ChannelId { get; }

    /// <summary>Gets the provider's transport within its channel.</summary>
    /// <value>The original, non-null transport identifier, interpreted together with <see cref="ChannelId" />.</value>
    public TransportId TransportId { get; }
}
