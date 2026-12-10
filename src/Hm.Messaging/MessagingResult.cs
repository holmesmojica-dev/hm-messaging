namespace Hm.Messaging;

/// <summary>Preserves a nonempty, immutable collection of individual outcomes and their aggregate acceptance status.</summary>
/// <remarks>
/// One request can produce several outcomes with the same request ID. This contract preserves supplied
/// order, references, and repetitions without deduplication. It does not validate calls or execute sends.
/// Aggregate success means acceptance by every represented provider operation, not final delivery.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// namespace MessagingResultExamples;
///
/// public static class Aggregation
/// {
///     public static MessagingResult Combine(MessageResult first, MessageResult second)
///     {
///         return MessagingResult.Create([first, second]);
///     }
/// }
/// </code>
/// </example>
public sealed class MessagingResult
{
    private MessagingResult(MessageResult[] results)
    {
        Results = Array.AsReadOnly(results);
        int accepted = results.Count(static result => result.Status == MessageStatus.Accepted);
        Status = accepted switch
        {
            0 => MessagingStatus.Failure,
            _ when accepted == results.Length => MessagingStatus.Success,
            _ => MessagingStatus.PartialSuccess
        };
    }

    /// <summary>Gets every individual provider outcome or routing failure represented by this aggregate.</summary>
    /// <value>A nonempty, unmodifiable snapshot without null elements; errors remain grouped within each result.</value>
    public IReadOnlyList<MessageResult> Results { get; }

    /// <summary>Gets the aggregate status calculated exclusively from the individual outcomes.</summary>
    /// <value>Success when all outcomes are accepted; partial success when some are accepted; failure when none are accepted.</value>
    public MessagingStatus Status { get; }

    /// <summary>Creates an aggregate by copying every supplied individual result.</summary>
    /// <param name="results">A non-null sequence containing at least one non-null result.</param>
    /// <returns>An immutable aggregate whose status is consistent with its result snapshot.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="results" /> is empty or contains a null element.</exception>
    /// <remarks>The sequence is enumerated once. Enumerator exceptions propagate unchanged. Subsequent
    /// input mutations cannot affect either the result list or the calculated status.</remarks>
    public static MessagingResult Create(IEnumerable<MessageResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        MessageResult[] snapshot = [.. results];
        return snapshot.Length == 0 || Array.Exists(snapshot, static result => result is null)
            ? throw new ArgumentException("A messaging aggregate requires at least one result and cannot contain null elements.", nameof(results))
            : new MessagingResult(snapshot);
    }
}
