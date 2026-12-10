namespace Hm.Messaging;

/// <summary>Describes the aggregate acceptance outcome of a nonempty collection of individual message results.</summary>
/// <remarks>
/// The aggregate is based on individual <see cref="MessageStatus" /> values, not a separate count of requests.
/// One request may produce multiple provider outcomes. Acceptance never implies effective recipient delivery.
/// This enumeration defines meanings only; it performs no sending or aggregation.
/// </remarks>
public enum MessagingStatus
{
    /// <summary>Every individual result was accepted.</summary>
    Success,

    /// <summary>At least one individual result was accepted and at least one was not accepted.</summary>
    PartialSuccess,

    /// <summary>No individual result was accepted.</summary>
    Failure
}
