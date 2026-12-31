namespace Hm.Messaging;

/// <summary>Describes a returned failure, optionally retaining a controlled exception for inspection.</summary>
/// <remarks>
/// <para>An expected failure can be represented without an exception. Supply a controlled
/// <see cref="MessagingException" /> through <see cref="Exception" /> when the cause should be inspectable.
/// This type retains supplied data; it does not catch exceptions, send messages, or initiate retries.</para>
/// <para>All properties are read-only. The exception is retained by reference rather than cloned or frozen;
/// inherited mutable exception state remains the consumer's responsibility. No relationship is required
/// between the error code, exception code, affected element, or transient indication.</para>
/// </remarks>
/// <example>
/// <code>
/// using System;
/// using Hm.Messaging;
/// var original = new InvalidOperationException("An unexpected operation failed.");
/// var captured = new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure,
///     "The operation could not complete.", original);
/// var error = new MessageError(captured.Code, captured.Message, exception: captured);
/// Exception? cause = error.Exception?.InnerException;
/// bool mayBeTemporary = error.IsTransient; // false unless explicitly set
/// </code>
/// </example>
/// <seealso cref="ValidationError" />
public sealed class MessageError
{
    /// <summary>Creates a returned failure without applying recovery or cross-property policies.</summary>
    /// <param name="code">The non-null Core or external catalog code identifying the failure.</param>
    /// <param name="message">A nonblank description; HM-authored messages should be in English.</param>
    /// <param name="isTransient">An optional indication of a temporary failure, false by default; not a retry instruction.</param>
    /// <param name="affectedElement">Optional element context, retained exactly, including null or blank strings.</param>
    /// <param name="exception">An optional controlled exception whose original reference and inner exception are retained.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code" /> or <paramref name="message" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="message" /> is empty or whitespace-only.</exception>
    public MessageError(ErrorCode code, string message, bool isTransient = false,
        string? affectedElement = null, MessagingException? exception = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        Message = message;
        IsTransient = isTransient;
        AffectedElement = affectedElement;
        Exception = exception;
    }

    /// <summary>Gets the failure identity for comparison without parsing the message.</summary>
    /// <value>The original non-null code, which may belong to an external catalog.</value>
    public ErrorCode Code { get; }

    /// <summary>Gets the explanation of this failure.</summary>
    /// <value>The original nonblank description without normalization.</value>
    public string Message { get; }

    /// <summary>Indicates whether the failure may be temporary.</summary>
    /// <value>The supplied indication, false by default; it guarantees neither recovery nor retry safety.</value>
    /// <remarks>Core does not automatically retry. The consumer decides how to respond; retries may cause duplicates.</remarks>
    public bool IsTransient { get; }

    /// <summary>Gets optional context identifying the affected element.</summary>
    /// <value>The original string, or null when omitted; Core does not interpret its syntax.</value>
    public string? AffectedElement { get; }

    /// <summary>Gets an optional captured failure without throwing it.</summary>
    /// <value>The original <see cref="MessagingException" /> reference, or null for an error without an exception.</value>
    /// <remarks>Inspect <see cref="Exception.InnerException" /> for the original cause when available.</remarks>
    public MessagingException? Exception { get; }
}
