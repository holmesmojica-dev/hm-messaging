namespace Hm.Messaging;

/// <summary>Associates an HM Messaging failure code with a descriptive message and optional original cause.</summary>
/// <remarks>
/// <para>Use <see cref="Code" /> for programmatic comparison and InnerException to inspect an original cause.
/// An exception retained in <see cref="MessageError.Exception" /> is data and is not automatically thrown.</para>
/// <para>Core wraps consumer configuration-result callback failures with
/// <see cref="CoreErrorCodeCatalog.UnexpectedFailure" /> and the original inner exception. Object construction
/// and option validation retain their standard argument and configuration exceptions. This exception type
/// does not perform validation, sending, catching, or cancellation orchestration.</para>
/// </remarks>
/// <example>
/// <code>
/// using System;
/// using Hm.Messaging;
/// var original = new InvalidOperationException("An operation failed.");
/// var failure = new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure,
///     "The operation could not continue safely.", original);
/// bool sameCause = ReferenceEquals(failure.InnerException, original); // true
/// </code>
/// </example>
public sealed class MessagingException : Exception
{
    /// <summary>Creates a coded exception without discarding its original cause.</summary>
    /// <param name="code">The non-null Core or external catalog code identifying the failure.</param>
    /// <param name="message">A nonblank descriptive message; HM-authored messages should be in English.</param>
    /// <param name="innerException">The original cause, if one exists; null is permitted.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code" /> or <paramref name="message" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="message" /> is empty or whitespace-only.</exception>
    /// <remarks>A code and message are always required; no constructor invents a default domain code.</remarks>
    public MessagingException(ErrorCode code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
    }

    /// <summary>Gets the failure identity without requiring callers to parse <see cref="Exception.Message" />.</summary>
    /// <value>The original non-null code; no request or provider identifiers are added to this exception.</value>
    public ErrorCode Code { get; }
}
