namespace Hm.Messaging;

/// <summary>Associates an HM Messaging failure code with a descriptive message and optional original cause.</summary>
/// <remarks>
/// <para>Expected failures belong in returned <see cref="MessageError" /> values. Future orchestration will
/// wrap unexpected isolated failures in this exception and retain it in <see cref="MessageError.Exception" />;
/// retaining an exception does not mean it was thrown to the consumer.</para>
/// <para>Globally invalid requests or critical failures that prevent safe continuation will instead require
/// throwing this exception. Consumer-requested cancellation remains <see cref="OperationCanceledException" />,
/// without wrapping. Object construction and configuration retain their applicable standard argument or
/// configuration exceptions. A consumer configuration-result callback failure is wrapped with
/// <see cref="CoreErrorCodeCatalog.UnexpectedFailure" /> and its original inner exception.
/// No sending, catching, or cancellation orchestration is implemented by this type.</para>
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
