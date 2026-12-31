namespace Hm.Messaging;

/// <summary>Describes one payload validation problem without performing validation or sending.</summary>
/// <remarks>
/// Codes can belong to Core or an independently defined provider catalog. Use one instance per detected
/// problem, then collect all problems in <see cref="ValidationResult.Failure" />. This type is independent
/// of <see cref="MessageError" />; callers can explicitly retain its code, message, and context when recording outcomes.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// var error = new ValidationError(CoreErrorCodeCatalog.ChannelMismatch,
///     "The payload channel is incompatible.", "ChannelId");
/// string message = error.Message;
/// </code>
/// </example>
public sealed class ValidationError
{
    /// <summary>Creates a validation problem while preserving all supplied values.</summary>
    /// <param name="code">The non-null code identifying this problem.</param>
    /// <param name="message">A nonblank description; HM-authored messages should be in English.</param>
    /// <param name="affectedElement">Optional element context, retained exactly, including null or blank strings.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code" /> or <paramref name="message" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="message" /> is empty or whitespace-only.</exception>
    public ValidationError(ErrorCode code, string message, string? affectedElement = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        Message = message;
        AffectedElement = affectedElement;
    }

    /// <summary>Gets the problem's identity for programmatic comparison.</summary>
    /// <value>The original non-null Core or external catalog code.</value>
    public ErrorCode Code { get; }

    /// <summary>Gets the explanation of the detected validation problem.</summary>
    /// <value>The original nonblank message without normalization.</value>
    public string Message { get; }

    /// <summary>Gets optional context identifying the affected payload element.</summary>
    /// <value>The original string, or null when no context was provided; Core does not interpret its syntax.</value>
    public string? AffectedElement { get; }
}
