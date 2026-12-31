namespace Hm.Messaging;

/// <summary>Identifies the outcome of an individual provider operation or a routing failure.</summary>
/// <remarks>
/// These states describe individual outcomes rather than the aggregate state of a messaging call.
/// Acceptance does not guarantee recipient delivery. The enumeration performs no routing, validation,
/// sending, or exception handling; associated result contracts enforce their own invariants.
/// </remarks>
/// <seealso cref="MessagingStatus" />
public enum MessageStatus
{
    /// <summary>The provider accepted the operation; final delivery is not guaranteed.</summary>
    Accepted,

    /// <summary>Provider-specific payload validation failed, preventing that provider's send.</summary>
    ValidationFailed,

    /// <summary>The provider reported an expected operational failure while attempting the send.</summary>
    SendFailed,

    /// <summary>Routing could not resolve a compatible provider operation, so no send was attempted for this outcome.</summary>
    NotAttempted,

    /// <summary>An unexpected exception affected an isolated operation rather than an expected failure result.</summary>
    /// <remarks>Inspect <see cref="MessageError.Exception" /> when a controlled cause was supplied; the enum itself captures no exception.</remarks>
    UnexpectedFailure
}
