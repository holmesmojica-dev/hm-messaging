namespace Hm.Messaging;

/// <summary>Combines an immutable message payload, a generated request identity, and one addressing mode.</summary>
/// <remarks>
/// <para>
/// Channel addressing selects all providers matching the payload's channel. Provider addressing selects
/// one instance whose channel must match the payload. Transport addressing selects all providers matching
/// both channel and transport. These are future routing semantics; this type performs no routing or sending.
/// </para>
/// <para>
/// Construction rejects null payloads, null payload channels, and null explicit identifiers. Provider and
/// transport addressing are mutually exclusive. Construction does not validate provider registration,
/// channel compatibility, payload type compatibility, or provider-specific content requirements.
/// </para>
/// <para>
/// The request retains the payload reference without copying or freezing its state. Payload implementations
/// must be immutable and reusable. Reusing a request preserves its identity, without idempotency or deduplication.
/// A null literal as the second factory argument is ambiguous between the two identifier overloads;
/// a typed null selects an overload but is rejected. Use <see cref="Create(IMessagePayload)" /> for channel addressing.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// namespace ConsumerExamples;
///
/// public static class RequestExample
/// {
///     public static MessageRequest[] Address(IMessagePayload payload)
///     {
///         var provider = ProviderId.Create(); // Retain for future registration/addressing.
///         var transport = TransportId.Create("org.example.transports.primary");
///         return [MessageRequest.Create(payload),
///             MessageRequest.Create(payload, provider),
///             MessageRequest.Create(payload, transport)];
///     }
/// }
/// </code>
/// </example>
public sealed class MessageRequest
{
    private MessageRequest(IMessagePayload payload, ProviderId? providerId, TransportId? transportId)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.ChannelId is null)
        {
            throw new ArgumentException("The payload must expose a non-null channel identifier.", nameof(payload));
        }

        if (providerId is not null && transportId is not null)
        {
            throw new ArgumentException("Provider and transport addressing cannot be combined.");
        }

        RequestId = Guid.NewGuid();
        Payload = payload;
        ProviderId = providerId;
        TransportId = transportId;
    }

    /// <summary>Gets the identity generated when this request was created.</summary>
    /// <value>A nonempty GUID that remains stable for the request's lifetime and provides no idempotency guarantee.</value>
    public Guid RequestId { get; }

    /// <summary>Gets the message data and communication channel for this request.</summary>
    /// <value>The original, non-null payload reference, whose channel was checked for null during construction.</value>
    /// <remarks>The implementation must remain immutable, including its channel and referenced state.</remarks>
    public IMessagePayload Payload { get; }

    /// <summary>Gets the explicitly selected provider instance, if any.</summary>
    /// <value>A retained provider identifier for provider addressing; otherwise, <see langword="null" />.</value>
    /// <remarks>When present, <see cref="TransportId" /> is null. Registration and channel compatibility are not checked here.</remarks>
    public ProviderId? ProviderId { get; }

    /// <summary>Gets the explicitly selected transport, if any.</summary>
    /// <value>A transport identifier for transport addressing; otherwise, <see langword="null" />.</value>
    /// <remarks>When present, <see cref="ProviderId" /> is null. This selection does not register or resolve a transport.</remarks>
    public TransportId? TransportId { get; }

    /// <summary>Creates a request addressed by its payload's channel.</summary>
    /// <param name="payload">An immutable, reusable payload exposing a non-null channel identifier.</param>
    /// <returns>A new request with a generated identity and no explicit provider or transport identifier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload" /> is <see langword="null" />.</exception>
    /// <exception cref="ArgumentException"><paramref name="payload" /> exposes a null <see cref="IMessagePayload.ChannelId" />.</exception>
    /// <remarks>Future routing will target all providers matching the channel. No routing is performed by this factory.</remarks>
    public static MessageRequest Create(IMessagePayload payload)
    {
        return new MessageRequest(payload, null, null);
    }

    /// <summary>Creates a request addressed to a specific provider instance.</summary>
    /// <param name="payload">An immutable, reusable payload exposing a non-null channel identifier.</param>
    /// <param name="providerId">The retained identity of the intended provider instance.</param>
    /// <returns>A new request with the supplied provider identifier, a generated request identity, and no transport selection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload" /> or <paramref name="providerId" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="payload" /> exposes a null <see cref="IMessagePayload.ChannelId" />.</exception>
    /// <remarks>Future routing must require the provider's channel to match the payload's channel. This factory does not check compatibility.</remarks>
    public static MessageRequest Create(IMessagePayload payload, ProviderId providerId)
    {
        ArgumentNullException.ThrowIfNull(providerId);
        return new MessageRequest(payload, providerId, null);
    }

    /// <summary>Creates a request addressed by its payload's channel and a transport.</summary>
    /// <param name="payload">An immutable, reusable payload exposing a non-null channel identifier.</param>
    /// <param name="transportId">The intended transport identity, which may be shared by multiple provider instances.</param>
    /// <returns>A new request with the supplied transport identifier, a generated request identity, and no provider selection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload" /> or <paramref name="transportId" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="payload" /> exposes a null <see cref="IMessagePayload.ChannelId" />.</exception>
    /// <remarks>Future routing will require exact matches for both channel and transport. This factory does not resolve providers.</remarks>
    public static MessageRequest Create(IMessagePayload payload, TransportId transportId)
    {
        ArgumentNullException.ThrowIfNull(transportId);
        return new MessageRequest(payload, null, transportId);
    }
}
