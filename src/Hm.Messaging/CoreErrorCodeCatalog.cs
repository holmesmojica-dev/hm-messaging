namespace Hm.Messaging;

/// <summary>Declares the stable error codes for Core-owned failures.</summary>
/// <remarks>
/// Each property retains one immutable instance. Providers may reuse these codes when their meanings
/// apply or define a sealed catalog derived from <see cref="Abstractions.ErrorCodeCatalog" />.
/// This static catalog is independent of that base; external catalogs inherit none of its members.
/// Every code retains this catalog type as its identity. These definitions do not implement
/// routing, request validation orchestration, or exception handling.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// ErrorCode code = CoreErrorCodeCatalog.ProviderNotFound;
/// bool missingProvider = code.Equals(CoreErrorCodeCatalog.ProviderNotFound);
/// string text = code.Value; // "PROVIDER_NOT_FOUND"
/// </code>
/// </example>
public static class CoreErrorCodeCatalog
{
    /// <summary>Identifies an explicitly addressed provider instance that is not registered.</summary>
    /// <value>The Core code <c>PROVIDER_NOT_FOUND</c>, usable when recording an unattempted routing result.</value>
    public static ErrorCode ProviderNotFound { get; } = ErrorCode.Create("PROVIDER_NOT_FOUND", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies a payload channel with no registered providers.</summary>
    /// <value>The Core code <c>CHANNEL_NOT_REGISTERED</c>, usable when recording an unattempted routing result.</value>
    public static ErrorCode ChannelNotRegistered { get; } = ErrorCode.Create("CHANNEL_NOT_REGISTERED", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies an explicitly addressed provider whose channel differs from the payload channel.</summary>
    /// <value>The Core code <c>CHANNEL_MISMATCH</c>, usable when recording an unattempted routing result.</value>
    public static ErrorCode ChannelMismatch { get; } = ErrorCode.Create("CHANNEL_MISMATCH", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies a transport with no registered providers within the requested channel.</summary>
    /// <value>The Core code <c>TRANSPORT_NOT_FOUND</c>, usable when recording an unattempted routing result.</value>
    public static ErrorCode TransportNotFound { get; } = ErrorCode.Create("TRANSPORT_NOT_FOUND", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies a null request, request collection, or collection element in a message-submission argument.</summary>
    /// <value>The Core code <c>NULL_REQUEST</c>, intended for a thrown <see cref="MessagingException" />.</value>
    public static ErrorCode NullRequest { get; } = ErrorCode.Create("NULL_REQUEST", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies a request collection with no requests in a message-submission argument.</summary>
    /// <value>The Core code <c>EMPTY_REQUESTS</c>, intended for a thrown <see cref="MessagingException" />.</value>
    public static ErrorCode EmptyRequests { get; } = ErrorCode.Create("EMPTY_REQUESTS", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies repeated request identities within one message-submission batch.</summary>
    /// <value>The Core code <c>DUPLICATE_REQUEST_ID</c>, intended for a thrown <see cref="MessagingException" />.</value>
    public static ErrorCode DuplicateRequestId { get; } = ErrorCode.Create("DUPLICATE_REQUEST_ID", typeof(CoreErrorCodeCatalog));

    /// <summary>Identifies an unexpected isolated failure or a critical failure that prevents safe continuation.</summary>
    /// <value>The Core code <c>UNEXPECTED_FAILURE</c>, usable in captured errors or thrown exceptions.</value>
    /// <remarks>Consumer cancellation retains <see cref="OperationCanceledException" /> rather than this code.</remarks>
    public static ErrorCode UnexpectedFailure { get; } = ErrorCode.Create("UNEXPECTED_FAILURE", typeof(CoreErrorCodeCatalog));
}
