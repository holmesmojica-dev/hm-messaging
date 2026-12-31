# Architecture

This guide describes current Core internals and approved boundaries for implementers and reviewers.
The local Master Document referenced by [AGENTS.md](../AGENTS.md) is the architecture authority;
this guide does not authorize future implementation. See the [README](../README.md) for consumer APIs.

## Components and dependency boundaries

Core uses `Hm.Messaging` for public contracts and `Hm.Messaging.Internal` for implementation details.
`Hm.Messaging.Abstractions` contains the external error-catalog creation boundary. Dependencies are native
.NET DI, configuration, options, and change-token primitives. Core is independent of concrete channels,
transports, provider implementations, and logging.

| Component | Current responsibility |
| --- | --- |
| Identifiers and MessageRequest | Immutable values, exact equality, structural validation, and exclusive request addressing criteria. |
| Validation/error/result contracts | Immutable snapshots of supplied facts, catalog-qualified errors, and calculated aggregate acceptance status. |
| IMessagingProvider | External provider validation/send contract; no concrete provider is supplied. |
| MessagingServiceCollectionExtensions / MessagingBuilder | Native singleton registration and fluent access to the original IServiceCollection. |
| Internal.Messaging | Validates registered provider identities and exposes an immutable ProviderInfo discovery snapshot. Both public send overloads throw NotSupportedException. |
| MessagingConfiguration | Centralized invariant-culture conversion, validation, normalization, option paths, and callback exception wrapping. |
| MessagingConfigurationMonitor | Internal reload subscription, synchronized effective state, FIFO callback delivery, and disposal. |
| SendScheduler | Domain-agnostic operation admission, shared concurrency, per-call cancellation, context isolation, and completion. |

There is no second container, additional provider registry, generic configuration monitoring framework,
internal logger, permanent worker, retry loop, timer, or persistent queue.

## Immutable contracts and identity

ChannelId and TransportId retain exact nonblank strings with ordinal equality and no normalization.
Reverse-domain naming is a recommendation for ChannelId only. Transport identity is relative to a channel;
a logical transport is the pair (ChannelId, TransportId). There is no prefix hierarchy or routing by namespace.
ProviderId preserves either a generated nonempty GUID or a supplied nonempty GUID.

MessageRequest retains a reusable immutable payload and a generated request identity. Channel belongs to the
payload; optional provider or transport criteria belong to the request and cannot be combined through its
public API. Reuse preserves identity without providing idempotency or deduplication.

ErrorCode is sealed; equality combines originating catalog runtime type with ordinal value. CoreErrorCodeCatalog
is static and independent of the abstract external creation boundary ErrorCodeCatalog. Sealed external catalogs
create their own codes and can reuse Core codes without inheriting them. Result factories defensively copy
nonempty failure collections and reject null elements. They preserve original element and exception references;
collections are immutable, but captured Exception objects retain their inherited mutable state.
MessageResult records one provider operation or unresolved routing outcome; MessagingResult calculates aggregate
status from a nonempty immutable snapshot. Acceptance never guarantees recipient delivery.

## Registration, discovery, and ownership

The three AddHmMessaging overloads register singleton factories without constructing a temporary container.
A pre-existing IMessaging descriptor blocks registration. IMessagingBuilder exposes the original native
IServiceCollection so external packages can register thread-safe singleton providers and dependencies.

The first IMessaging resolution validates that at least one provider exists, every identity is non-null, and
ProviderId values are unique regardless of implementation type. Core does not replace provider identities.
ProviderInfo snapshots expose only ProviderId, ChannelId, and TransportId. GetProviders is implemented;
discovery extensions filter that snapshot by exact values without caches or additional interface members. Multiple provider instances may share a channel/transport pair.

Native DI owns factory-created singleton resources. Consumers own directly registered instances and supplied
configuration roots. Independent containers have independent monitors and scheduler capacity. Provider packages
own transport resources, external-operation timeouts, thread safety, and cooperative cancellation.

## Configuration state and monitoring

MessagingOptions supplies a default limit of one and RoundRobin strategy. The action overload stores a fixed normalized copy and never
subscribes. The IConfiguration overload reads relative MaxConcurrentSends and SchedulingStrategy keys. Missing or invalid text
is rejected; zero normalizes to one, positive int values above 32 normalize to 32, and negatives are rejected.
Concurrency conversion uses invariant integer parsing. Initial missing strategy defaults to RoundRobin;
other strategy input must be a case-insensitive enum member name, never numeric text. Configuration is never rewritten by Core.

Initial strategy validation distinguishes a missing property from a provider-visible key with a null value.
When the indexer returns null, key presence is checked through IConfiguration.GetChildren with an ordinal,
case-insensitive comparison. A visible null is rejected at registration and singleton initialization. Child-key
enumeration stays outside internal locks and participates in the initialization generation check. A provider
that omits the key and returns null exposes no distinction from absence through IConfiguration; the initial
default applies in that case. The shared ReadStrategy operation supplies both raw text and observable presence
to registration, initialization, and runtime monitoring, without inspecting concrete providers.

Registration validates before adding descriptors. Valid initial values are silent; initial normalization can
notify once with PreviousValue null. A callback failure prevents partial registration. Singleton initialization
is a separate fail-fast boundary: the monitor subscribes, then reads a fresh silent baseline outside internal locks and synchronizes its publication
before publishing its scheduler. Invalid initialization releases the subscription and throws OptionsValidationException;
correcting configuration permits a later resolution attempt. No partial monitor or scheduler is cached on failure.

After initialization, native change-token observation reads both raw values outside internal locks, then
compares text ordinally under the state lock before conversion. Strategy comparison also includes the last
observed presence flag. Introducing a visible null after initial absence therefore reports Rejected while
retaining the effective strategy; removing that null key is another distinct observation. Identical text and
presence produce no repeated notice. Each changed property is validated independently;
invalid or removed properties retain their last valid effective values. Initially absent strategy is monitored.
Both changed effective values are adopted through one synchronized Scheduler.UpdateConfiguration call, preventing
admission with an intermediate combination. Unchanged effective state does not update the scheduler. Changed raw
text can still produce a notification. Initialization checks reload generation before publishing the baseline,
so a reload during its external reads forces a fresh silent read.

The callback receives one immutable list of immutable results per observed reload, with unchanged properties
excluded. PreviousValue and EffectiveValue are invariant text; typed state remains internal. Concurrency results
precede strategy results. State is adopted before notices, including adoption of a strategy with a transition
still in progress. Callbacks run FIFO, one at a time outside locks; a blocked callback does not prevent observation
of independently delivered reloads. There is no polling, permanent worker, or additional monitoring framework.

A callback exception is wrapped in MessagingException with CoreErrorCodeCatalog.UnexpectedFailure and the original
InnerException. Pending notices are discarded without rollback or retries; later changes may recover. Propagation
occurs on the reload/drain context, and configuration infrastructure may wrap it. The consumer must handle callback
faults. Synchronous notification chains, including the JSON file provider, can delay delivery of subsequent reloads
while a callback blocks. Core cannot apply changes it has not received; no asynchronous workaround is supplied.

Disposal unsubscribes and discards pending notices without waiting for a callback already claimed for execution.
That callback may finish afterwards; no later callback claims or updates are admitted. The monitor does not own
or dispose configuration. See the [configuration guide](../README.md#provider-registration-and-configuration)
for consumer examples, initialization recovery, and the JSON source limitation.

## Send scheduler

The internal singleton groups independent `Func<CancellationToken, Task<TResult>>` operations by logical
call. All result types share the same capacity. New calls join the tail; one operation is admitted per turn,
and a call with remaining work returns to the tail. Available slots are filled immediately and released
individually. Admission fairness does not imply completion order, delivery order, or bounded latency.

Reservation, committed start, cancellation, limit changes, and release are synchronized. A reservation
counts against capacity immediately. Cancellation before committed start skips the delegate; after committed
start the operation receives the original token and retains its slot until actual termination. Pending work
is removed promptly. A cancelled call waits only for its own active work, then completes with cancellation
and no partial results. Noncooperative work can delay its own call. Consumer token sources are never cancelled.

Each logical call captures its originating .NET execution context before enumerating operations. Every
operation starts in that call's captured context, including `AsyncLocal` values, and normal async continuations
preserve it. Operations do not inherit the context of another completing call, a cancellation callback, or a
configuration reload. `ExecutionContext.SuppressFlow()` is respected: a call submitted with flow suppressed
starts operations in a context-neutral thread-pool environment. Native context restoration isolates operations
from one another, and context-change notification handlers run outside Core locks. Context capture does not
deep-copy mutable objects referenced by AsyncLocal values; their ownership remains the consumer's responsibility.

Results retain input-operation order. Each position contains an encapsulated OperationOutcome<TResult>
with either its successful result or an immutable list of original exceptions. A failed outcome does not expose
a successful result. Synchronous faults and every original fault from an asynchronous task are preserved once,
without duplicating await's representative exception. Individual faults never fault the scheduling call or hide
other successes. Remaining eligible work continues, and capacity is released exactly once. Requested call
cancellation takes precedence and returns no normal partial collection. The scheduler creates no domain errors
or results; future Messaging owns domain-specific error conversion. Cancellation registrations are unregistered
without waiting under scheduler locks.

### Admission strategies and transitions

RoundRobin retains its pending ready queue and tail requeue behavior. A separate linked list retains the original
arrival order of unfinished logical calls, including calls whose remaining work is already active. Sequential
admits only from the oldest unfinished call, using available capacity within that call. It cannot start another
call while the selected call has active work, even if all its delegates have already been admitted.

Both modes use one shared capacity pool. Limit changes and strategy adoption occur under the same scheduler lock.
A RoundRobin-to-Sequential transition pauses new admission until all admitted reservations terminate; pending
calls then resume in original arrival order. Sequential-to-RoundRobin resumes admission immediately, including
while work remains active. Switching back to RoundRobin during a drain cancels only that transition. Repeated
updates preserve operations, outcomes, and tokens; the latest valid strategy prevails.

Limit increases admit additional work; reductions retain active reservations until termination and block new
admission while capacity is occupied. One-shot asynchronous dispatch keeps delegates off the monitor's update
stack. No permanent worker, polling loop, timer, retry, or logging service is introduced. Public routing, sending,
and cancellation orchestration are deferred; GetProviders and its metadata extensions remain available.

## Public sending boundary

The IMessaging interface specifies approved sending behavior, but the registered implementation supplies only
provider discovery. Both SendAsync overloads throw NotSupportedException immediately, including for invalid or
cancelled input. Internal scheduler behavior is not a claim of operational public sending.

The approved future implementation must validate the complete call structure and resolve the batch before
starting sends. Globally null requests/sequences/elements, empty batches, and duplicate input request IDs cause
`MessagingException` with `NullRequest`, `EmptyRequests`, or `DuplicateRequestId`, respectively, without sending.
Critical failures that prevent safe continuation are also thrown. Expected operation failures are returned;
unexpected provider exceptions are isolated, wrapped with the original InnerException, and retained through
MessageError.Exception while other operations continue. These policies are documented contracts, not executed here.

Future public sending will use the shared [scheduler](#send-scheduler), rather than a distributed limit
or provider-specific lock. Providers must remain safe for concurrent calls; connecting orchestration to that
scheduler remains unimplemented.

## Routing and isolation

Approved future routing uses exact identifiers, never namespace parsing, prefixes, hierarchy, or concrete
provider type inspection. Channel addressing selects all providers in the payload channel; provider addressing
selects that compatible instance; transport addressing selects the exact channel/transport pair.

Future validation is per provider: synchronous payload type/content validation precedes that provider's send.
A failure blocks only the affected provider; independent selected providers continue. There is no all-or-nothing
validation barrier. Structural request validation and result construction do not execute these steps.
MessageResult.NotAttempted already validates the supplied routing metadata combinations documented in the
[consumer result guide](../README.md#approved-routing-metadata), without resolving a provider or executing routing.

### Future public cancellation examples

The following examples require an implementation supplied outside these contracts. They demonstrate consumer
token ownership; they do not implement the scheduler or cancellation orchestration:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Hm.Messaging;

namespace MessagingCancellationExamples;

public static class CancellationScopes
{
    public static Task<MessagingResult> OneCallAsync(IMessaging messaging,
        MessageRequest request, CancellationToken individualToken)
    {
        return messaging.SendAsync(request, individualToken);
    }

    public static Task<MessagingResult[]> IndependentProvidersAsync(IMessaging messaging,
        IMessagePayload payload, ProviderId first, ProviderId second,
        CancellationToken firstToken, CancellationToken secondToken)
    {
        return Task.WhenAll(messaging.SendAsync(MessageRequest.Create(payload, first), firstToken),
            messaging.SendAsync(MessageRequest.Create(payload, second), secondToken));
    }

    public static Task<MessagingResult[]> SharedAcrossChannelsAsync(IMessaging messaging,
        MessageRequest firstChannelRequest, MessageRequest secondChannelRequest, CancellationToken sharedToken)
    {
        return Task.WhenAll(messaging.SendAsync(firstChannelRequest, sharedToken),
            messaging.SendAsync(secondChannelRequest, sharedToken));
    }

    public static async Task<MessagingResult> LinkedAsync(IMessaging messaging,
        MessageRequest request, CancellationToken globalToken, CancellationToken individualToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(globalToken, individualToken);
        return await messaging.SendAsync(request, linked.Token).ConfigureAwait(false);
    }

    public static async Task InspectAsync(IMessaging messaging, MessageRequest request, CancellationToken token)
    {
        try
        {
            MessagingResult result = await messaging.SendAsync(request, token).ConfigureAwait(false);
            Console.WriteLine(result.Status);
        }
        catch (MessagingException failure)
        {
            Console.WriteLine($"{failure.Code.Value}: {failure.Message}");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("The caller cancelled the operation.");
        }
    }
}
```

An independent token per call allows individual cancellation. Separate provider-addressed calls allow
per-provider cancellation; separate channel-addressed calls with independent tokens allow per-channel
cancellation. Sharing one token cancels every associated call, even across channels. Linked sources combine
global and individual signals. A single batch has one token for all its channels/providers and cannot cancel
an internal subset selectively. Core never cancels the consumer's token sources.

The future implementation must remove cancelled pending work immediately and signal active providers. It must
await those active operations' actual termination before propagating an unwrapped `OperationCanceledException`,
without returning a partial aggregate. Active operations hold their slots until they really finish; other calls
continue unless they share the token. Providers own cooperative cancellation and external-operation timeouts;
a noncooperative provider may delay termination. Previously accepted sends are not rolled back. Retrying an
uncertain acceptance can duplicate sends; no retries, idempotency, or deduplication are supplied by these contracts.

## Current architectural limitations

Routing execution, provider send orchestration, public cancellation orchestration, concrete providers, delivery
tracking, automatic retries, and dependency-injection extensions for official providers are unavailable.
The scheduler accepts internal delegates only and is not connected to provider sending. Future work requires
explicit human authorization; no additional behavior is implied by interfaces or examples.
