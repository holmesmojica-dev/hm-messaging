namespace Hm.Messaging;

/// <summary>Holds an immutable snapshot of all problems found by a payload validation operation.</summary>
/// <remarks>
/// This contract does not run validators. <see cref="IsValid" /> is derived exclusively from
/// <see cref="Errors" />. A failure preserves supplied error references, their order, and repetitions.
/// Future orchestration will convert each error to a separate <see cref="MessageError" /> with the same
/// code, message and affected element and with <see cref="MessageError.IsTransient" /> false.
/// That conversion and sending behavior are not implemented by this type.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// ValidationResult valid = ValidationResult.Success();
/// ValidationResult invalid = ValidationResult.Failure([
///     new ValidationError(MessagingErrorCode.ChannelMismatch, "The payload channel is incompatible.")]);
/// bool hasProblems = !invalid.IsValid;
/// foreach (ValidationError error in invalid.Errors)
/// {
///     string explanation = error.Message;
/// }
/// </code>
/// </example>
public sealed class ValidationResult
{
    private static readonly ValidationResult Successful = new([]);

    private ValidationResult(ValidationError[] errors)
    {
        Errors = Array.AsReadOnly(errors);
    }

    /// <summary>Gets the validation problems in their supplied order.</summary>
    /// <value>A non-null, unmodifiable snapshot containing no null elements; empty for success.</value>
    public IReadOnlyList<ValidationError> Errors { get; }

    /// <summary>Indicates whether validation reported no problems.</summary>
    /// <value>True exactly when <see cref="Errors" /> is empty.</value>
    public bool IsValid => Errors.Count == 0;

    /// <summary>Returns a valid result with no errors.</summary>
    /// <returns>An immutable successful result that can safely be shared between callers.</returns>
    public static ValidationResult Success()
    {
        return Successful;
    }

    /// <summary>Creates a failed result by copying every supplied validation problem.</summary>
    /// <param name="errors">A non-null sequence containing at least one non-null error.</param>
    /// <returns>An invalid result holding an immutable snapshot of the sequence, without deduplication.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errors" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="errors" /> is empty or contains a null element.</exception>
    /// <remarks>The sequence is enumerated once. Exceptions raised by its enumerator propagate unchanged.
    /// Subsequent changes to the input collection do not affect the result.</remarks>
    public static ValidationResult Failure(IEnumerable<ValidationError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        ValidationError[] snapshot = [.. errors];
        if (snapshot.Length == 0)
        {
            throw new ArgumentException("A failed validation result must contain at least one error.", nameof(errors));
        }

        foreach (ValidationError error in snapshot)
        {
            if (error is null)
            {
                throw new ArgumentException("Validation errors cannot contain null elements.", nameof(errors));
            }
        }

        return new ValidationResult(snapshot);
    }
}
