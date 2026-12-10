namespace Hm.Messaging;

/// <summary>Reports whether a provider accepted one send, or preserves the errors explaining its failure.</summary>
/// <remarks>
/// Acceptance is not proof of final delivery. Results do not perform sending, validation, retries, or
/// exception handling. Error references are retained, including any captured exception's inherited mutable
/// state; the collection itself is an immutable snapshot. All errors, their order, and repetitions are preserved.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// ProviderSendResult accepted = ProviderSendResult.Accepted();
/// ProviderSendResult failed = ProviderSendResult.Failed([
///     new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, "The operation was not accepted.")]);
/// bool wasAccepted = accepted.IsAccepted; // true, not a delivery guarantee
/// bool hasErrors = !failed.IsAccepted; // true
/// </code>
/// </example>
/// <seealso cref="IMessagingProvider.SendAsync" />
public sealed class ProviderSendResult
{
    private static readonly ProviderSendResult AcceptedResult = new([]);

    private ProviderSendResult(MessageError[] errors)
    {
        Errors = Array.AsReadOnly(errors);
    }

    /// <summary>Indicates whether the provider accepted the send.</summary>
    /// <value>True exactly when <see cref="Errors" /> is empty; otherwise, false.</value>
    public bool IsAccepted => Errors.Count == 0;

    /// <summary>Gets all errors associated with a send that was not accepted.</summary>
    /// <value>A non-null, unmodifiable list with no null elements; empty only for acceptance.</value>
    public IReadOnlyList<MessageError> Errors { get; }

    /// <summary>Returns an immutable acceptance result without errors.</summary>
    /// <returns>A result whose <see cref="IsAccepted" /> is true, suitable for sharing between callers.</returns>
    public static ProviderSendResult Accepted()
    {
        return AcceptedResult;
    }

    /// <summary>Creates a failure result by taking a defensive snapshot of the supplied errors.</summary>
    /// <param name="errors">A non-null sequence containing at least one non-null error.</param>
    /// <returns>A result whose <see cref="IsAccepted" /> is false and whose errors cannot be modified.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errors" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="errors" /> is empty or contains a null element.</exception>
    /// <remarks>The sequence is enumerated once; exceptions raised by its enumerator propagate unchanged.
    /// Later changes to an input array or list cannot alter the result. Error objects are not cloned.</remarks>
    public static ProviderSendResult Failed(IEnumerable<MessageError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        MessageError[] snapshot = [.. errors];
        return snapshot.Length == 0 || Array.Exists(snapshot, static error => error is null)
            ? throw new ArgumentException("A failed provider result requires at least one error and cannot contain null elements.", nameof(errors))
            : new ProviderSendResult(snapshot);
    }
}
