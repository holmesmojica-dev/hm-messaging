namespace Hm.Messaging;

/// <summary>Defines message-submission signatures and synchronous provider discovery.</summary>
/// <remarks>The registered Core singleton implements provider discovery. Both SendAsync overloads
/// throw <see cref="NotSupportedException" /> synchronously for every input, including null requests
/// and cancelled tokens. They do not validate requests, invoke providers, observe cancellation, or return
/// a result task. Use <see cref="GetProviders" /> and <see cref="MessagingDiscoveryExtensions" /> to
/// inspect immutable provider metadata without exposing instances or configuration.</remarks>
/// <example>
/// <code>
/// using System.Collections.Generic;
/// using Hm.Messaging;
/// namespace MessagingDiscoveryExamples;
/// public static class Queries
/// {
///     public static IReadOnlyList&lt;ProviderInfo&gt; InChannel(IMessaging messaging, ChannelId channel)
///         => messaging.GetProviders(channel);
/// }
/// </code>
/// </example>
public interface IMessaging
{
    /// <summary>Declares submission of one request; the registered Core implementation does not support sending.</summary>
    /// <param name="request">The request describing a payload and its targeting criteria.</param>
    /// <param name="cancellationToken">The cancellation signal declared by this contract; the built-in implementation does not observe it.</param>
    /// <returns>The declared task-based result. The built-in implementation throws synchronously instead of returning a task.</returns>
    /// <exception cref="NotSupportedException">Always thrown by the registered Core implementation, before argument validation.</exception>
    Task<MessagingResult> SendAsync(MessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Declares batch submission; the registered Core implementation does not support sending.</summary>
    /// <param name="requests">The request sequence described by the submission contract.</param>
    /// <param name="cancellationToken">The declared cancellation signal; the built-in implementation does not observe it.</param>
    /// <returns>The declared aggregate-result task. The built-in implementation throws synchronously instead.</returns>
    /// <exception cref="NotSupportedException">Always thrown by the registered Core implementation, including for invalid or cancelled input.</exception>
    Task<MessagingResult> SendAsync(IEnumerable<MessageRequest> requests, CancellationToken cancellationToken = default);

    /// <summary>Returns the immutable metadata snapshot for configured provider instances.</summary>
    /// <returns>A non-null read-only collection exposing only provider, channel, and transport identifiers.</returns>
    /// <remarks>Metadata includes no provider objects, implementation types, credentials, or configuration.
    /// Filter with <see cref="MessagingDiscoveryExtensions" /> or LINQ. A transport-only extension query
    /// matches transport values across channels; a logical transport identity includes the channel.</remarks>
    IReadOnlyList<ProviderInfo> GetProviders();
}
