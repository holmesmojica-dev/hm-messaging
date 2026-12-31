namespace Hm.Messaging;

/// <summary>Defines provider discovery and the contract for future public sending orchestration.</summary>
/// <remarks>
/// <para>The current built-in singleton implements registration and provider discovery. Both <c>SendAsync</c>
/// overloads immediately throw <see cref="NotSupportedException" /> until orchestration is implemented. The sending, cancellation,
/// and scheduling guarantees below define future public orchestration. The internal scheduler is implemented in isolation.</para>
/// <para>Implementations must validate the complete call structure and resolve its batch before starting
/// sends. Provider addressing selects one instance compatible with the payload channel; transport addressing
/// selects providers matching both channel and transport; channel addressing selects all providers of that
/// channel. Resolution failures become individual not-attempted results with the approved requested metadata.</para>
/// <para>Each selected provider validates payload type and content synchronously without network operations
/// before its own send. Validation failure prevents only that send. Each validation error becomes an independent
/// message error preserving code, message and element context with transient false. Expected provider errors
/// are preserved. Unexpected provider exceptions are isolated per operation, wrapped in MessagingException
/// with the original inner exception, and retained in the corresponding MessageError; other operations continue.</para>
/// <para>Implementations must support concurrent calls. The internal singleton scheduler shares its
/// send limit across calls in one DI instance: default one, configurable from one through 32, not a distributed
/// limit. Round Robin assigns free slots per call, requeues calls with pending work, and admits new calls at
/// the end. Each operation releases its own slot exactly once. Fairness ensures opportunities for progress,
/// not delivery ordering, maximum latency, or provider-specific locking. Internal scheduling implements RoundRobin and Sequential; its connection to public sending remains deferred.
/// Sequential selects calls in original arrival order, allowing concurrency within only the selected call.
/// Runtime strategy transitions preserve active work and use the same capacity pool.</para>
/// <para>Future public cancellation removes that call's pending operations and signals its active providers. Await actual
/// termination of those active operations before propagating an unwrapped OperationCanceledException, without
/// a partial aggregate. Active operations retain their slots until termination. Independent calls continue
/// unless they share the cancelled token. Providers own cooperative cancellation and external timeouts;
/// a noncooperative provider may delay completion. Acceptance cannot be rolled back; retries can duplicate sends.</para>
/// <para>The sending examples require an external orchestration implementation; discovery works with the
/// registered Core singleton. Separate calls with independent tokens enable
/// cancellation per provider or per channel; a shared token cancels every associated call. A batch call has
/// one token for all its operations and cannot selectively cancel an internal subset.</para>
/// </remarks>
/// <example>
/// <code>
/// using System.Linq;
/// using System.Threading;
/// using System.Threading.Tasks;
/// using Hm.Messaging;
///
/// namespace MessagingContractExamples;
///
/// public static class ProviderQuery
/// {
///     public static ProviderInfo[] InChannel(IMessaging messaging, ChannelId channel)
///     {
///         return messaging.GetProviders().Where(info => info.ChannelId == channel).ToArray();
///     }
///
///     public static Task&lt;MessagingResult&gt; OneCallAsync(IMessaging messaging,
///         MessageRequest request, CancellationToken individualToken)
///     {
///         return messaging.SendAsync(request, individualToken);
///     }
///
///     public static Task&lt;MessagingResult[]&gt; IndependentProvidersAsync(IMessaging messaging,
///         IMessagePayload payload, ProviderId first, ProviderId second,
///         CancellationToken firstToken, CancellationToken secondToken)
///     {
///         return Task.WhenAll(messaging.SendAsync(MessageRequest.Create(payload, first), firstToken),
///             messaging.SendAsync(MessageRequest.Create(payload, second), secondToken));
///     }
///
///     public static Task&lt;MessagingResult[]&gt; SharedAcrossChannelsAsync(IMessaging messaging,
///         MessageRequest firstChannelRequest, MessageRequest secondChannelRequest, CancellationToken sharedToken)
///     {
///         return Task.WhenAll(messaging.SendAsync(firstChannelRequest, sharedToken),
///             messaging.SendAsync(secondChannelRequest, sharedToken));
///     }
///
///     public static async Task&lt;MessagingResult&gt; LinkedAsync(IMessaging messaging,
///         MessageRequest request, CancellationToken globalToken, CancellationToken individualToken)
///     {
///         using var linked = CancellationTokenSource.CreateLinkedTokenSource(globalToken, individualToken);
///         return await messaging.SendAsync(request, linked.Token).ConfigureAwait(false);
///     }
/// }
/// </code>
/// </example>
public interface IMessaging
{
    /// <summary>Defines sending one request and aggregating its provider outcomes or routing failures.</summary>
    /// <param name="request">The non-null request; reuse preserves its identity without providing idempotency.</param>
    /// <param name="cancellationToken">The caller's cancellation signal for all operations of this call.</param>
    /// <returns>A task producing a nonempty aggregate, even for one request. Acceptance is not proof of delivery.</returns>
    /// <exception cref="MessagingException">Under the future sending contract, the request is null (NullRequest), or a critical failure prevents safe continuation.</exception>
    /// <exception cref="OperationCanceledException">Under the future sending contract, the caller cancels; active operations terminate before cancellation propagates.</exception>
    /// <exception cref="NotSupportedException">The current built-in implementation does not yet send messages.</exception>
    /// <remarks>The built-in implementation throws NotSupportedException synchronously for every call,
    /// including null or cancelled input. The following behavior belongs to future orchestration.
    /// A null argument is globally invalid and starts no sends. Consumer cancellation is not wrapped.
    /// One token covers every selected provider in this call; use separate calls for selective cancellation.</remarks>
    Task<MessagingResult> SendAsync(MessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Defines sending a batch while preserving request identity and each operation's errors.</summary>
    /// <param name="requests">A nonempty sequence of non-null requests with distinct request IDs within this call.</param>
    /// <param name="cancellationToken">The cancellation signal shared by every request and selected provider in this call.</param>
    /// <returns>A task producing a nonempty aggregate of all individual outcomes, with errors grouped per outcome.</returns>
    /// <exception cref="MessagingException">Under the future sending contract, the sequence or an element is null (NullRequest), the sequence is empty
    /// (EmptyRequests), IDs repeat (DuplicateRequestId), or a critical failure prevents safe continuation.</exception>
    /// <exception cref="OperationCanceledException">Under the future sending contract, the caller cancels; active operations terminate before cancellation propagates.</exception>
    /// <exception cref="NotSupportedException">The current built-in implementation does not yet send messages.</exception>
    /// <remarks>The built-in implementation throws NotSupportedException synchronously for every call,
    /// including invalid or cancelled input. Future orchestration must reject globally invalid structure before starting any send. Repeated IDs
    /// across separate calls are allowed and do not provide deduplication. Shared tokens cancel all associated
    /// calls, even across channels. Linked tokens can combine individual and global cancellation without Core
    /// cancelling the consumer's token sources. No partial aggregate is returned on consumer cancellation.</remarks>
    Task<MessagingResult> SendAsync(IEnumerable<MessageRequest> requests, CancellationToken cancellationToken = default);

    /// <summary>Synchronously returns metadata for the configured provider instances.</summary>
    /// <returns>A non-null read-only collection of immutable descriptors exposing only instance, channel,
    /// and transport identifiers; no provider instances, implementation types, credentials, or configuration.</returns>
    /// <remarks>Consumers filter with LINQ using exact identifiers. Logical transport identity includes its
    /// channel. The registered singleton implements this single parameterless discovery contract.
    /// Use <see cref="MessagingDiscoveryExtensions" /> for synchronous instance/channel/transport queries;
    /// transport-only filtering deliberately matches values across channels.</remarks>
    IReadOnlyList<ProviderInfo> GetProviders();
}
