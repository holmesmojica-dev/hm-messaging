namespace Hm.Messaging;

/// <summary>Defines a configured provider instance that validates payloads and submits individual sends.</summary>
/// <remarks>
/// <para>Implementations declare stable, non-null instance, channel, and transport identifiers. A transport
/// is identified within its channel; multiple provider instances can share both channel and transport.
/// Core defines no concrete providers or identifier values.</para>
/// <para>Providers are intended for singleton use and must support concurrent calls to both methods without
/// mutating reusable payloads. Implementations own the thread safety and lifetime of their resources and
/// their external-operation timeouts. The interface supplies no synchronization or registration.</para>
/// <para>Validation is synchronous and performs no network operations. Future Core orchestration will validate
/// each selected provider before attempting its send; a validation failure will affect only that provider.
/// This interface implements neither routing nor orchestration, retries, or exception isolation.</para>
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// namespace ProviderContractExamples;
///
/// public static class ProviderInspection
/// {
///     public static ProviderInfo Describe(IMessagingProvider provider)
///     {
///         return new ProviderInfo(provider.ProviderId, provider.ChannelId, provider.TransportId);
///     }
/// }
/// </code>
/// </example>
/// <seealso cref="IMessagePayload" />
public interface IMessagingProvider
{
    /// <summary>Gets the identity of this configured provider instance.</summary>
    /// <value>A non-null identifier retained for the instance's lifetime, distinct from other configured instances.</value>
    ProviderId ProviderId { get; }

    /// <summary>Gets the communication channel supported by this provider.</summary>
    /// <value>A stable, non-null channel identifier used to determine payload compatibility.</value>
    ChannelId ChannelId { get; }

    /// <summary>Gets the transport identity within this provider's channel.</summary>
    /// <value>A stable, non-null transport identifier; its logical identity is the pair with <see cref="ChannelId" />.</value>
    /// <remarks>Other configured instances may share the same channel and transport pair.</remarks>
    TransportId TransportId { get; }

    /// <summary>Checks payload type compatibility and provider-specific content requirements without network operations.</summary>
    /// <param name="payload">The non-null, immutable payload to inspect without modification.</param>
    /// <returns>A non-null result containing all detected validation problems, or success when none are found.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload" /> is null.</exception>
    /// <remarks>Implementations must be thread-safe. Expected incompatibilities are validation errors rather
    /// than thrown exceptions. Validation does not imply that a later send will be accepted or delivered.</remarks>
    ValidationResult ValidatePayload(IMessagePayload payload);

    /// <summary>Asynchronously submits a compatible payload through this provider.</summary>
    /// <param name="payload">The non-null, immutable payload, whose compatibility and content must be validated before sending.</param>
    /// <param name="cancellationToken">The caller's cancellation signal, forwarded to cancellable external operations.</param>
    /// <returns>A task producing a non-null acceptance result or the expected operational errors for this send.
    /// Acceptance means the provider accepted the operation, not that the recipient received the message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload" /> is null.</exception>
    /// <exception cref="OperationCanceledException">The caller requests cancellation of the operation.</exception>
    /// <remarks>
    /// Implementations must be thread-safe, cooperate with cancellation before and during external work,
    /// and preserve essential invariants even when called directly. Consumer cancellation remains unwrapped.
    /// Expected operational failures are returned in <see cref="ProviderSendResult.Errors" />; unexpected
    /// exceptions can propagate to the caller. No isolation wrapper is supplied here. Cancellation cannot
    /// undo a previously accepted operation, and retrying an uncertain outcome may duplicate it.
    /// </remarks>
    Task<ProviderSendResult> SendAsync(IMessagePayload payload, CancellationToken cancellationToken = default);
}
