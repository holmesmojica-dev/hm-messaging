namespace Hm.Messaging;

/// <summary>Declares the stable error codes for Core-owned failures.</summary>
/// <remarks>
/// Each property retains one immutable instance. Providers may reuse these codes when their meanings
/// apply or define their own sealed <see cref="ErrorCode" /> catalog. These definitions do not implement
/// routing, request validation orchestration, or exception handling.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// ErrorCode code = MessagingErrorCode.ProviderNotFound;
/// bool missingProvider = code.Equals(MessagingErrorCode.ProviderNotFound);
/// string text = code.Value; // "PROVIDER_NOT_FOUND"
/// </code>
/// </example>
public sealed class MessagingErrorCode : ErrorCode
{
    private MessagingErrorCode(string value) : base(value) { }

    /// <summary>Identifies an explicitly addressed provider instance that is not registered.</summary>
    /// <value>The Core code <c>PROVIDER_NOT_FOUND</c>, intended for a future unattempted routing result.</value>
    public static MessagingErrorCode ProviderNotFound { get; } = new("PROVIDER_NOT_FOUND");

    /// <summary>Identifies a payload channel with no registered providers.</summary>
    /// <value>The Core code <c>CHANNEL_NOT_REGISTERED</c>, intended for a future unattempted routing result.</value>
    public static MessagingErrorCode ChannelNotRegistered { get; } = new("CHANNEL_NOT_REGISTERED");

    /// <summary>Identifies an explicitly addressed provider whose channel differs from the payload channel.</summary>
    /// <value>The Core code <c>CHANNEL_MISMATCH</c>, intended for a future unattempted routing result.</value>
    public static MessagingErrorCode ChannelMismatch { get; } = new("CHANNEL_MISMATCH");

    /// <summary>Identifies a transport with no registered providers within the requested channel.</summary>
    /// <value>The Core code <c>TRANSPORT_NOT_FOUND</c>, intended for a future unattempted routing result.</value>
    public static MessagingErrorCode TransportNotFound { get; } = new("TRANSPORT_NOT_FOUND");

    /// <summary>Identifies a null request, request collection, or collection element at the future send boundary.</summary>
    /// <value>The Core code <c>NULL_REQUEST</c>, intended for a thrown <see cref="MessagingException" />.</value>
    public static MessagingErrorCode NullRequest { get; } = new("NULL_REQUEST");

    /// <summary>Identifies a request collection with no requests at the future send boundary.</summary>
    /// <value>The Core code <c>EMPTY_REQUESTS</c>, intended for a thrown <see cref="MessagingException" />.</value>
    public static MessagingErrorCode EmptyRequests { get; } = new("EMPTY_REQUESTS");

    /// <summary>Identifies repeated request identities within one future send call.</summary>
    /// <value>The Core code <c>DUPLICATE_REQUEST_ID</c>, intended for a thrown <see cref="MessagingException" />.</value>
    public static MessagingErrorCode DuplicateRequestId { get; } = new("DUPLICATE_REQUEST_ID");

    /// <summary>Identifies an unexpected isolated failure or a critical failure that prevents safe continuation.</summary>
    /// <value>The Core code <c>UNEXPECTED_FAILURE</c>, usable in captured errors or thrown exceptions.</value>
    /// <remarks>Consumer cancellation retains <see cref="OperationCanceledException" /> rather than this code.</remarks>
    public static MessagingErrorCode UnexpectedFailure { get; } = new("UNEXPECTED_FAILURE");
}
