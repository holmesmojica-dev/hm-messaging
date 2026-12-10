namespace Hm.Messaging;

/// <summary>Captures one provider outcome or routing failure associated with an original message request.</summary>
/// <remarks>
/// <para>Factories retain the original request identity and payload channel. Provider outcomes require a
/// selected provider matching that channel and any explicit provider or transport criterion in the request;
/// routing failures preserve the requested criteria specified by
/// their Core error codes. No factory performs provider discovery, routing, payload validation, or sending.</para>
/// <para>Acceptance contains no errors and is not a delivery guarantee. Every other status contains an
/// immutable snapshot of at least one error. Order, repeated errors, and original error references are
/// preserved; captured exceptions retain their inherited mutable state. Failure factories enumerate their
/// error sequences once and propagate exceptions from the enumerator unchanged.</para>
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// namespace MessageResultExamples;
///
/// public static class RecordedOutcome
/// {
///     public static MessageResult RecordAcceptance(MessageRequest request, ProviderInfo selectedProvider)
///     {
///         return MessageResult.Accepted(request, selectedProvider);
///     }
/// }
/// </code>
/// </example>
public sealed class MessageResult
{
    private MessageResult(Guid requestId, ProviderId? providerId, ChannelId channelId,
        TransportId? transportId, MessageStatus status, MessageError[] errors)
    {
        RequestId = requestId;
        ProviderId = providerId;
        ChannelId = channelId;
        TransportId = transportId;
        Status = status;
        Errors = Array.AsReadOnly(errors);
    }

    /// <summary>Gets the identity of the request that produced this outcome.</summary>
    /// <value>The original <see cref="MessageRequest.RequestId" />, unchanged even when a request is reused.</value>
    public Guid RequestId { get; }

    /// <summary>Gets the selected provider identity or the requested identity retained for a routing failure.</summary>
    /// <value>For provider outcomes, the selected instance. For provider-not-found or channel-mismatch
    /// routing errors, the requested instance; otherwise, null. A requested identity does not imply registration.</value>
    public ProviderId? ProviderId { get; }

    /// <summary>Gets the communication channel of the original payload.</summary>
    /// <value>A non-null payload channel, including when an incompatible provider caused a routing failure.</value>
    public ChannelId ChannelId { get; }

    /// <summary>Gets the selected transport or the requested transport retained for a routing failure.</summary>
    /// <value>For provider outcomes, the selected transport. For transport-not-found, the requested transport;
    /// for channel-not-registered, the requested transport if supplied; otherwise, null.</value>
    /// <remarks>Logical transport identity is the pair with <see cref="ChannelId" />. Provider-not-found
    /// and channel-mismatch errors always have null transport metadata.</remarks>
    public TransportId? TransportId { get; }

    /// <summary>Gets the outcome category for this operation or routing failure.</summary>
    /// <value>The state chosen by the factory; acceptance indicates provider acceptance rather than delivery.</value>
    public MessageStatus Status { get; }

    /// <summary>Gets the errors belonging exclusively to this individual outcome.</summary>
    /// <value>A non-null, unmodifiable list without null elements; empty exactly for acceptance.</value>
    public IReadOnlyList<MessageError> Errors { get; }

    /// <summary>Records acceptance by a selected provider without errors.</summary>
    /// <param name="request">The original request, exposing its stable, non-null payload channel.</param>
    /// <param name="provider">The selected provider metadata, matching the payload channel and any requested provider or transport identifier.</param>
    /// <returns>An accepted result retaining the request identity and all selected provider identifiers.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request" /> or <paramref name="provider" /> is null.</exception>
    /// <exception cref="ArgumentException">The payload channel is null, or the provider mismatches that channel
    /// or an explicit provider/transport criterion. Provider mismatches name <paramref name="provider" />.</exception>
    public static MessageResult Accepted(MessageRequest request, ProviderInfo provider)
    {
        return ForProvider(request, provider, MessageStatus.Accepted, []);
    }

    /// <summary>Records provider-specific validation errors that prevented that provider's send.</summary>
    /// <param name="request">The original request, exposing its stable, non-null payload channel.</param>
    /// <param name="provider">The selected provider metadata, matching the payload channel and any requested provider or transport identifier.</param>
    /// <param name="errors">One or more non-null errors already describing the validation problems.</param>
    /// <returns>A validation-failed result with all selected identifiers and an immutable error snapshot.</returns>
    /// <exception cref="ArgumentNullException">The request, provider, or error sequence is null.</exception>
    /// <exception cref="ArgumentException">The payload channel is null; the provider mismatches the payload channel
    /// or an explicit provider/transport criterion; or errors are empty or contain null. Provider mismatches name <paramref name="provider" />.</exception>
    /// <remarks>This factory does not call validators or convert <see cref="ValidationError" /> objects.</remarks>
    public static MessageResult ValidationFailed(MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)
    {
        return ForProvider(request, provider, MessageStatus.ValidationFailed, CopyErrors(errors));
    }

    /// <summary>Records expected operational errors returned by a selected provider's send attempt.</summary>
    /// <param name="request">The original request, exposing its stable, non-null payload channel.</param>
    /// <param name="provider">The selected provider metadata, matching the payload channel and any requested provider or transport identifier.</param>
    /// <param name="errors">One or more non-null operational errors, preserved without modification.</param>
    /// <returns>A send-failed result with all selected identifiers and an immutable error snapshot.</returns>
    /// <exception cref="ArgumentNullException">The request, provider, or error sequence is null.</exception>
    /// <exception cref="ArgumentException">The payload channel is null; the provider mismatches the payload channel
    /// or an explicit provider/transport criterion; or errors are empty or contain null. Provider mismatches name <paramref name="provider" />.</exception>
    public static MessageResult SendFailed(MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)
    {
        return ForProvider(request, provider, MessageStatus.SendFailed, CopyErrors(errors));
    }

    /// <summary>Records errors associated with an unexpected isolated provider failure.</summary>
    /// <param name="request">The original request, exposing its stable, non-null payload channel.</param>
    /// <param name="provider">The selected provider metadata, matching the payload channel and any requested provider or transport identifier.</param>
    /// <param name="errors">One or more non-null errors; captured causes can be inspected through <see cref="MessageError.Exception" />.</param>
    /// <returns>An unexpected-failure result with all selected identifiers and an immutable error snapshot.</returns>
    /// <exception cref="ArgumentNullException">The request, provider, or error sequence is null.</exception>
    /// <exception cref="ArgumentException">The payload channel is null; the provider mismatches the payload channel
    /// or an explicit provider/transport criterion; or errors are empty or contain null. Provider mismatches name <paramref name="provider" />.</exception>
    /// <remarks>The caller supplies already-controlled errors. This factory does not catch, wrap, or throw provider exceptions.</remarks>
    public static MessageResult UnexpectedFailure(MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)
    {
        return ForProvider(request, provider, MessageStatus.UnexpectedFailure, CopyErrors(errors));
    }

    /// <summary>Records a routing failure using only the original requested criteria allowed by its error codes.</summary>
    /// <param name="request">The original request; its payload channel is always retained.</param>
    /// <param name="errors">One or more non-null, non-transient Core routing errors compatible with the same metadata.</param>
    /// <returns>A not-attempted result with an immutable error snapshot and the approved requested identifiers.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request" /> or <paramref name="errors" /> is null.</exception>
    /// <exception cref="ArgumentException">The payload channel is null; errors are empty, contain null, are transient,
    /// use unsupported codes, or require identifiers unavailable in the request or incompatible with each other.</exception>
    /// <remarks>
    /// <para><see cref="CoreErrorCodeCatalog.ProviderNotFound" /> and <see cref="CoreErrorCodeCatalog.ChannelMismatch" />
    /// require the requested provider ID and retain no transport. <see cref="CoreErrorCodeCatalog.ChannelNotRegistered" />
    /// retains no provider and the requested transport if supplied. <see cref="CoreErrorCodeCatalog.TransportNotFound" />
    /// retains no provider and requires the requested transport.</para>
    /// <para>Every retained channel is the payload channel, never an incompatible provider's channel.
    /// All error codes must permit the same metadata. Codes are compared by catalog and value, not text alone.
    /// This factory does not determine whether registration or routing actually failed.</para>
    /// </remarks>
    public static MessageResult NotAttempted(MessageRequest request, IEnumerable<MessageError> errors)
    {
        ChannelId channel = PayloadChannel(request);
        MessageError[] snapshot = CopyErrors(errors);
        ErrorCode firstCode = snapshot[0].Code;
        ProviderId? providerId = firstCode == CoreErrorCodeCatalog.ProviderNotFound || firstCode == CoreErrorCodeCatalog.ChannelMismatch
            ? request.ProviderId : null;
        TransportId? transportId = firstCode == CoreErrorCodeCatalog.ChannelNotRegistered || firstCode == CoreErrorCodeCatalog.TransportNotFound
            ? request.TransportId : null;
        foreach (MessageError error in snapshot)
        {
            if (error.IsTransient || !RoutingMetadataMatches(error.Code, providerId, transportId, request.TransportId))
            {
                throw new ArgumentException("Routing errors must be non-transient Core codes compatible with the requested metadata.", nameof(errors));
            }
        }

        return new MessageResult(request.RequestId, providerId, channel, transportId, MessageStatus.NotAttempted, snapshot);
    }

    private static bool RoutingMetadataMatches(ErrorCode code, ProviderId? providerId, TransportId? transportId, TransportId? requestedTransport)
    {
        return code switch
        {
            var value when value == CoreErrorCodeCatalog.ProviderNotFound || value == CoreErrorCodeCatalog.ChannelMismatch =>
                providerId is not null && transportId is null,
            var value when value == CoreErrorCodeCatalog.ChannelNotRegistered =>
                providerId is null && transportId == requestedTransport,
            var value when value == CoreErrorCodeCatalog.TransportNotFound =>
                providerId is null && transportId is not null && transportId == requestedTransport,
            _ => false
        };
    }

    private static MessageResult ForProvider(MessageRequest request, ProviderInfo provider, MessageStatus status, MessageError[] errors)
    {
        ChannelId channel = PayloadChannel(request);
        ArgumentNullException.ThrowIfNull(provider);
        return provider.ChannelId != channel ||
            (request.ProviderId is not null && request.ProviderId != provider.ProviderId) ||
            (request.TransportId is not null && request.TransportId != provider.TransportId)
            ? throw new ArgumentException("The selected provider must match the payload channel and any requested provider or transport identifier.", nameof(provider))
            : new MessageResult(request.RequestId, provider.ProviderId, channel, provider.TransportId, status, errors);
    }

    private static ChannelId PayloadChannel(MessageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Payload.ChannelId ?? throw new ArgumentException("The request must expose a non-null payload channel.", nameof(request));
    }

    private static MessageError[] CopyErrors(IEnumerable<MessageError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        MessageError[] snapshot = [.. errors];
        return snapshot.Length == 0 || Array.Exists(snapshot, static error => error is null)
            ? throw new ArgumentException("A failed message result requires at least one error and cannot contain null elements.", nameof(errors))
            : snapshot;
    }
}
